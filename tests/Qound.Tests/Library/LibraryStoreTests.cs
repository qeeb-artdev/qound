using System.Text.Json;
using Qound.Core.Library;
using Xunit.Abstractions;

namespace Qound.Tests.Library;

/// <summary>Every test uses its own temp folder, deleted afterwards. Nothing touches the real %AppData%.</summary>
public sealed class LibraryStoreTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "qound-library-" + Guid.NewGuid().ToString("N"));
    private readonly ITestOutputHelper output;

    public LibraryStoreTests(ITestOutputHelper output) => this.output = output;

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private LibraryStore NewStore() => new(folder);

    private string FilePath => Path.Combine(folder, LibraryStore.FileName);

    private string BadFilePath => Path.Combine(folder, LibraryStore.BadFileName);

    private string SoundsFolder => Path.Combine(folder, "Sounds");

    private void WriteFile(string text)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(FilePath, text);
    }

    private void AddSoundFiles(params string[] names)
    {
        Directory.CreateDirectory(SoundsFolder);
        foreach (var name in names)
        {
            File.WriteAllBytes(Path.Combine(SoundsFolder, name), [1, 2, 3]);
        }
    }

    /// <summary>A library.json with one entry per file name, written with real JSON escaping.</summary>
    private void WriteEntries(params string[] fileNames) =>
        WriteFile(JsonSerializer.Serialize(new { version = 1, clips = fileNames.Select(f => new { fileName = f }) }));

    private static Clip FullClip(int n) => new()
    {
        Id = Guid.NewGuid(),
        Name = $"Clip {n}",
        FileName = $"Clip {n}.mp3",
        VolumePercent = 150 - n,
        Hotkey = $"Ctrl+Num{n}",
        Duration = TimeSpan.FromMilliseconds(1500 + n),
        Waveform = Waveform.From([(byte)n, 0, 128, 255]),
        AddedAt = new DateTimeOffset(2026, 12, 16, 10, n, 0, TimeSpan.FromHours(8)),
    };

    [Fact]
    public void Missing_file_gives_an_empty_library()
    {
        var result = NewStore().Load();

        Assert.Empty(result.Clips);
        Assert.Null(result.Message);
        Assert.False(result.WasRebuilt);
        Assert.False(File.Exists(BadFilePath));
    }

    [Fact]
    public void Round_trip_keeps_every_field_and_the_order()
    {
        Clip[] clips = [FullClip(3), FullClip(1), FullClip(2)];

        NewStore().Save(clips);
        var loaded = NewStore().Load();

        Assert.Null(loaded.Message);
        Assert.Equal(clips, loaded.Clips);
    }

    [Fact]
    public void Missing_fields_use_defaults()
    {
        WriteFile("""{ "clips": [ { "fileName": "Airhorn.mp3" } ] }""");

        var result = NewStore().Load();

        Assert.Null(result.Message);
        var clip = Assert.Single(result.Clips);
        Assert.NotEqual(Guid.Empty, clip.Id);
        Assert.Equal("Airhorn", clip.Name);
        Assert.Equal("Airhorn.mp3", clip.FileName);
        Assert.Equal(100, clip.VolumePercent);
        Assert.Null(clip.Hotkey);
        Assert.Null(clip.Duration);
        Assert.True(clip.Waveform.IsEmpty);
    }

    [Fact]
    public void Unknown_fields_are_ignored()
    {
        WriteFile("""{ "version": 2, "folders": [], "clips": [ { "fileName": "a.wav", "colour": "red" } ] }""");

        var result = NewStore().Load();

        Assert.Null(result.Message);
        Assert.Equal("a.wav", Assert.Single(result.Clips).FileName);
    }

    [Fact]
    public void Volume_is_kept_between_0_and_150_on_load()
    {
        WriteFile("""{ "clips": [ { "fileName": "a.wav", "volumePercent": 500 }, { "fileName": "b.wav", "volumePercent": -5 } ] }""");

        var clips = NewStore().Load().Clips;

        Assert.Equal([150, 0], clips.Select(c => c.VolumePercent));
    }

    [Fact]
    public void Missing_or_repeated_ids_get_new_ids()
    {
        var id = Guid.NewGuid();
        WriteFile($$"""{ "clips": [ { "fileName": "a.wav", "id": "{{id}}" }, { "fileName": "b.wav", "id": "{{id}}" }, { "fileName": "c.wav" } ] }""");

        var clips = NewStore().Load().Clips;

        Assert.Equal(id, clips[0].Id);
        Assert.Equal(3, clips.Select(c => c.Id).Distinct().Count());
        Assert.DoesNotContain(Guid.Empty, clips.Select(c => c.Id));
    }

    [Theory]
    [InlineData(@"..\evil.mp3")]
    [InlineData("../evil.mp3")]
    [InlineData(@"sub\a.mp3")]
    [InlineData("sub/a.mp3")]
    [InlineData(@"C:\Windows\a.mp3")]
    [InlineData("C:a.mp3")]
    [InlineData(@"\\server\share\a.mp3")]
    [InlineData(@"\a.mp3")]
    [InlineData("a.mp3:stream")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("...")]
    [InlineData("a.mp3.")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a?.mp3")]
    [InlineData("CON.mp3")]
    [InlineData("nul")]
    [InlineData("a\u0000.mp3")]
    public void Entries_whose_file_name_is_not_a_plain_name_are_dropped(string fileName)
    {
        WriteEntries("Good.mp3", fileName);

        var result = NewStore().Load();

        Assert.Null(result.Message);
        Assert.Equal("Good.mp3", Assert.Single(result.Clips).FileName);
    }

    [Fact]
    public void Entries_with_no_file_name_are_dropped()
    {
        WriteFile("""{ "clips": [ { "name": "Ghost" }, { "fileName": null }, null, { "fileName": "Good.mp3" } ] }""");

        var result = NewStore().Load();

        Assert.Equal("Good.mp3", Assert.Single(result.Clips).FileName);
    }

    [Theory]
    [InlineData("Airhorn.mp3")]
    [InlineData("Airhorn (2).MP3")]
    [InlineData("Ça va.flac")]
    [InlineData(".hidden.wav")]
    public void Plain_file_names_are_kept(string fileName)
    {
        WriteEntries(fileName);

        Assert.Equal(fileName, Assert.Single(NewStore().Load().Clips).FileName);
    }

    [Fact]
    public void In_memory_flags_are_never_saved()
    {
        NewStore().Save([FullClip(1) with { IsMissing = true, CannotPlay = true, Duration = TimeSpan.FromMinutes(11) }]);

        var text = File.ReadAllText(FilePath);
        var loaded = Assert.Single(NewStore().Load().Clips);

        Assert.DoesNotContain("isMissing", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cannotPlay", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("isLong", text, StringComparison.OrdinalIgnoreCase);
        Assert.False(loaded.IsMissing);
        Assert.False(loaded.CannotPlay);
        Assert.True(loaded.IsLong);
    }

    [Fact]
    public void Flags_in_a_hand_edited_file_are_ignored()
    {
        WriteFile("""{ "clips": [ { "fileName": "a.wav", "isMissing": true, "cannotPlay": true } ] }""");

        var clip = Assert.Single(NewStore().Load().Clips);

        Assert.False(clip.IsMissing);
        Assert.False(clip.CannotPlay);
    }

    [Fact]
    public void File_has_a_version_and_hotkeys_as_key_chip_text()
    {
        NewStore().Save([FullClip(1) with { Hotkey = "Ctrl+Num1" }, FullClip(2) with { Hotkey = null }]);

        var text = File.ReadAllText(FilePath);
        // Printed so it can be read with: dotnet test --logger "console;verbosity=detailed"
        output.WriteLine(text);
        using var doc = JsonDocument.Parse(text);

        Assert.Equal(LibraryFile.CurrentVersion, doc.RootElement.GetProperty("version").GetInt32());
        Assert.Contains("\"hotkey\": \"Ctrl+Num1\"", text);
        Assert.Equal(JsonValueKind.Null, doc.RootElement.GetProperty("clips")[1].GetProperty("hotkey").ValueKind);
    }

    [Fact]
    public void A_good_save_leaves_no_temp_file()
    {
        var store = NewStore();
        store.Save([FullClip(1)]);
        store.Save([FullClip(1), FullClip(2)]);

        Assert.Equal([LibraryStore.FileName], Directory.GetFiles(folder).Select(Path.GetFileName));
    }

    [Fact]
    public void A_failed_save_throws_and_keeps_the_old_file()
    {
        var store = NewStore();
        store.Save([FullClip(1)]);
        var before = File.ReadAllText(FilePath);
        Directory.CreateDirectory(Path.Combine(folder, LibraryStore.TempFileName));

        Assert.ThrowsAny<Exception>(() => store.Save([FullClip(2)]));

        Assert.Equal(before, File.ReadAllText(FilePath));
    }

    [Fact]
    public void Damaged_file_is_kept_as_bad_json_and_the_list_is_rebuilt_from_sounds_with_the_message()
    {
        const string damaged = """{ "clips": [ { "fileName": "b.mp3" """;
        WriteFile(damaged);
        AddSoundFiles("b.mp3", "Zed.flac", "A.wav", "c.OGG", "notes.txt", "d.wav.part", "e.wav.tmp");

        var result = NewStore().Load();

        Assert.True(result.WasRebuilt);
        Assert.Equal("Your library was rebuilt because its file was damaged.", result.Message);
        Assert.Equal(damaged, File.ReadAllText(BadFilePath));
        Assert.Equal(["A.wav", "b.mp3", "c.OGG", "Zed.flac"], result.Clips.Select(c => c.FileName));
        Assert.Equal(["A", "b", "c", "Zed"], result.Clips.Select(c => c.Name));
        Assert.All(result.Clips, clip =>
        {
            Assert.NotEqual(Guid.Empty, clip.Id);
            Assert.Null(clip.Hotkey);
            Assert.Equal(100, clip.VolumePercent);
            Assert.Null(clip.Duration);
            Assert.True(clip.Waveform.IsEmpty);
        });
        Assert.Equal(result.Clips.Count, result.Clips.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void Rebuilt_list_is_saved_at_once()
    {
        WriteFile("{ broken");
        AddSoundFiles("Airhorn.mp3", "Bell.wav");

        var rebuilt = NewStore().Load();
        var reloaded = NewStore().Load();

        Assert.Null(reloaded.Message);
        Assert.Equal(rebuilt.Clips, reloaded.Clips);
    }

    [Fact]
    public void Rebuild_with_no_sounds_folder_gives_an_empty_library_with_the_message()
    {
        WriteFile("not json");

        var result = NewStore().Load();

        Assert.Empty(result.Clips);
        Assert.Equal(LibraryMessages.Rebuilt, result.Message);
    }

    [Theory]
    [InlineData("{ this is not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[1, 2, 3]")]
    [InlineData("""{ "clips": "Airhorn.mp3" }""")]
    [InlineData("""{ "clips": [ { "fileName": "a.wav", "volumePercent": "loud" } ] }""")]
    [InlineData("""{ "clips": [ { "fileName": "a.wav", "duration": "long" } ] }""")]
    [InlineData("""{ "clips": [ { "fileName": "a.wav", "waveform": "@@ not base64 @@" } ] }""")]
    [InlineData("""{ "clips": [ { "fileName": "a.wav", "waveform": [1, 2] } ] }""")]
    [InlineData("""{ "clips": [ { "fileName": "a.wav", "id": "not a guid" } ] }""")]
    public void Damaged_file_gives_the_spec_message(string content)
    {
        WriteFile(content);
        AddSoundFiles("Airhorn.mp3");

        var result = NewStore().Load();

        Assert.Equal("Your library was rebuilt because its file was damaged.", result.Message);
        Assert.Equal("Airhorn", Assert.Single(result.Clips).Name);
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
}
