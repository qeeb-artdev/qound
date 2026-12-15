using System.Text.Json;
using Qound.Core.Settings;
using Xunit.Abstractions;

namespace Qound.Tests.Settings;

/// <summary>Every test uses its own temp folder, deleted afterwards. Nothing touches the real %AppData%.</summary>
public sealed class SettingsStoreTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "qound-settings-" + Guid.NewGuid().ToString("N"));
    private readonly ITestOutputHelper output;

    public SettingsStoreTests(ITestOutputHelper output) => this.output = output;

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private SettingsStore NewStore() => new(folder);

    private string FilePath => Path.Combine(folder, SettingsStore.FileName);

    private string BadFilePath => Path.Combine(folder, SettingsStore.BadFileName);

    private void WriteFile(string text)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(FilePath, text);
    }

    /// <summary>Every field set to something other than its default.</summary>
    private static QoundSettings AllChanged() => new()
    {
        PersonalVolume = 40,
        OthersVolume = 55,
        MicVoiceOn = false,
        MicVoiceVolume = 65,
        NoiseCancellation = NoiseCancellation.HighQuality,
        NoiseStrength = 25,
        PlayingClipRule = PlayingClipRule.Overlap,
        HotkeysOn = false,
        StopAllKey = "Ctrl+End",
        ToggleHotkeysKey = "F12",
        OpenQoundKey = "Ctrl+Shift+Q",
        StartWithWindows = false,
        CloseToTray = false,
        FirstCloseDialogShown = true,
        CheckForUpdates = false,
        SpeakerDeviceId = "{0.0.0.00000000}.{speaker}",
        MicDeviceId = "{0.0.1.00000000}.{mic}",
        VirtualMicDeviceId = "{0.0.0.00000000}.{cable}",
        SetupCompleted = true,
        SetupStep = 3,
    };

    [Fact]
    public void Default_folder_is_Qound_under_AppData()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        Assert.Equal(Path.Combine(appData, "Qound"), SettingsStore.DefaultFolder);
        Assert.Equal(SettingsStore.DefaultFolder, SettingsStore.CreateDefault().Folder);
    }

    [Fact]
    public void Missing_file_loads_the_defaults_with_no_message()
    {
        var result = NewStore().Load();

        Assert.Equal(new QoundSettings(), result.Settings);
        Assert.Null(result.Message);
        Assert.False(result.WasReset);
        Assert.False(File.Exists(BadFilePath));
    }

    [Fact]
    public void Save_then_load_gives_back_every_value()
    {
        var store = NewStore();
        store.Update(_ => AllChanged());

        var loaded = NewStore().Load();

        Assert.Equal(AllChanged(), loaded.Settings);
        Assert.Null(loaded.Message);
    }

    [Fact]
    public void Setup_completed_and_setup_step_survive_a_round_trip()
    {
        NewStore().Update(s => s with { SetupCompleted = true, SetupStep = 2 });

        var loaded = NewStore().Load().Settings;

        Assert.True(loaded.SetupCompleted);
        Assert.Equal(2, loaded.SetupStep);
    }

    [Fact]
    public void Save_writes_current_settings_and_creates_the_folder()
    {
        var store = NewStore();

        store.Save();

        Assert.True(File.Exists(FilePath));
        Assert.Equal(new QoundSettings(), NewStore().Load().Settings);
    }

    [Fact]
    public void File_has_a_version_and_readable_enum_text()
    {
        NewStore().Update(s => s with { NoiseCancellation = NoiseCancellation.HighQuality, PlayingClipRule = PlayingClipRule.Stop });

        var text = File.ReadAllText(FilePath);
        output.WriteLine(text);
        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;

        Assert.Equal(QoundSettings.CurrentVersion, root.GetProperty("version").GetInt32());
        Assert.Equal("HighQuality", root.GetProperty("noiseCancellation").GetString());
        Assert.Equal("Stop", root.GetProperty("playingClipRule").GetString());
        Assert.Contains("\"openQoundKey\": \"Ctrl+Alt+Q\"", text);
    }

    [Fact]
    public void Default_file_content()
    {
        NewStore().Save();

        // Printed so it can be read with: dotnet test --logger "console;verbosity=detailed"
        output.WriteLine(File.ReadAllText(FilePath));
    }

    [Fact]
    public void Fields_missing_from_an_older_file_use_their_defaults()
    {
        WriteFile("""{ "version": 1, "personalVolume": 30 }""");

        var result = NewStore().Load();

        Assert.Null(result.Message);
        Assert.Equal(new QoundSettings { PersonalVolume = 30 }, result.Settings);
    }

    [Fact]
    public void Unknown_fields_are_ignored()
    {
        WriteFile("""{ "version": 2, "othersVolume": 20, "somethingNew": [1, 2, 3] }""");

        var result = NewStore().Load();

        Assert.Null(result.Message);
        Assert.Equal(20, result.Settings.OthersVolume);
    }

    [Fact]
    public void Out_of_range_values_in_the_file_are_clamped()
    {
        WriteFile("""{ "personalVolume": 500, "noiseStrength": -20, "setupStep": -1, "noiseCancellation": 7, "stopAllKey": null }""");

        var s = NewStore().Load().Settings;

        Assert.Equal(100, s.PersonalVolume);
        Assert.Equal(0, s.NoiseStrength);
        Assert.Equal(0, s.SetupStep);
        Assert.Equal(NoiseCancellation.Standard, s.NoiseCancellation);
        Assert.Equal("", s.StopAllKey);
    }

    [Theory]
    [InlineData("{ this is not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[1, 2, 3]")]
    [InlineData("""{ "personalVolume": "loud" }""")]
    [InlineData("""{ "noiseCancellation": "Extreme" }""")]
    public void Damaged_file_loads_the_defaults_with_the_spec_message(string content)
    {
        WriteFile(content);

        var result = NewStore().Load();

        Assert.Equal(new QoundSettings(), result.Settings);
        Assert.True(result.WasReset);
        Assert.Equal("Settings were reset because the file was damaged.", result.Message);
    }

    [Fact]
    public void Damaged_file_is_renamed_to_settings_bad_json()
    {
        const string damaged = "{ \"personalVolume\": 4";
        WriteFile(damaged);

        NewStore().Load();

        Assert.False(File.Exists(FilePath));
        Assert.Equal(damaged, File.ReadAllText(BadFilePath));
    }

    [Fact]
    public void An_older_bad_file_is_replaced_by_the_new_one()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(BadFilePath, "older damage");
        WriteFile("newer damage");

        NewStore().Load();

        Assert.Equal("newer damage", File.ReadAllText(BadFilePath));
    }

    [Fact]
    public void After_a_reset_the_next_save_writes_a_good_file()
    {
        WriteFile("{ broken");
        var store = NewStore();
        store.Load();

        store.Update(s => s with { PersonalVolume = 10 });

        var reloaded = NewStore().Load();
        Assert.Null(reloaded.Message);
        Assert.Equal(10, reloaded.Settings.PersonalVolume);
    }

    [Fact]
    public void A_good_save_leaves_no_temp_file()
    {
        var store = NewStore();
        store.Update(s => s with { PersonalVolume = 10 });
        store.Update(s => s with { PersonalVolume = 20 });

        Assert.Equal(new[] { SettingsStore.FileName }, Directory.GetFiles(folder).Select(Path.GetFileName));
    }

    [Fact]
    public void A_failed_save_leaves_the_old_file_intact()
    {
        var store = NewStore();
        store.Update(s => s with { PersonalVolume = 40 });
        var before = File.ReadAllText(FilePath);

        // A folder where the temp file goes makes the write fail, on any OS.
        Directory.CreateDirectory(Path.Combine(folder, SettingsStore.TempFileName));

        Assert.ThrowsAny<Exception>(() => store.Update(s => s with { PersonalVolume = 90 }));
        Assert.Equal(before, File.ReadAllText(FilePath));
        Assert.Equal(new[] { SettingsStore.FileName }, Directory.GetFiles(folder).Select(Path.GetFileName));
        Assert.Equal(40, NewStore().Load().Settings.PersonalVolume);
    }

    [Fact]
    public void A_failed_save_does_not_change_current_or_raise_changed()
    {
        var store = NewStore();
        store.Save();
        Directory.CreateDirectory(Path.Combine(folder, SettingsStore.TempFileName));
        var raised = 0;
        store.Changed += (_, _) => raised++;

        Assert.ThrowsAny<Exception>(() => store.Update(s => s with { OthersVolume = 5 }));

        Assert.Equal(100, store.Current.OthersVolume);
        Assert.Equal(0, raised);
    }

    [Fact]
    public void A_stale_temp_file_from_a_crash_does_not_block_saving()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, SettingsStore.TempFileName), "half writ");
        var store = NewStore();

        store.Update(s => s with { PersonalVolume = 33 });

        Assert.Equal(33, NewStore().Load().Settings.PersonalVolume);
        Assert.False(File.Exists(Path.Combine(folder, SettingsStore.TempFileName)));
    }

    [Fact]
    public void Update_raises_changed_once_with_old_and_new_values()
    {
        var store = NewStore();
        var events = new List<SettingsChangedEventArgs>();
        store.Changed += (_, e) => events.Add(e);

        var changed = store.Update(s => s with { MicVoiceOn = false });

        Assert.True(changed);
        var e = Assert.Single(events);
        Assert.True(e.OldSettings.MicVoiceOn);
        Assert.False(e.NewSettings.MicVoiceOn);
        Assert.Same(store.Current, e.NewSettings);
    }

    [Fact]
    public void Update_with_no_real_change_raises_nothing_and_writes_nothing()
    {
        var store = NewStore();
        var raised = 0;
        store.Changed += (_, _) => raised++;

        var changed = store.Update(s => s with { PersonalVolume = 100 });

        Assert.False(changed);
        Assert.Equal(0, raised);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Update_clamps_before_saving()
    {
        var store = NewStore();

        store.Update(s => s with { PersonalVolume = 250 });

        Assert.Equal(100, store.Current.PersonalVolume);
        Assert.Equal(100, NewStore().Load().Settings.PersonalVolume);
    }

    [Fact]
    public void Load_raises_no_changed_event()
    {
        NewStore().Update(s => s with { PersonalVolume = 10 });
        var store = NewStore();
        var raised = 0;
        store.Changed += (_, _) => raised++;

        store.Load();

        Assert.Equal(0, raised);
        Assert.Equal(10, store.Current.PersonalVolume);
    }
}
