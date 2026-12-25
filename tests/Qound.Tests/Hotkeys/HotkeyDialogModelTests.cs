using Qound.Core.Hotkeys;
using Qound.Core.Settings;
using Qound.Tests.Library;

namespace Qound.Tests.Hotkeys;

public sealed class HotkeyDialogModelTests : LibraryFixture
{
    [Fact]
    public async Task Dialog_validates_conflicts_clears_and_cancels()
    {
        var library = LoadedLibrary();
        await library.ImportAsync([SourceFile("Airhorn.mp3"), SourceFile("Bruh.mp3")]);
        var airhorn = library.Clips[0];
        var bruh = library.Clips[1];
        library.SetHotkey(airhorn.Id, "Num1");
        library.SetHotkey(bruh.Id, "Num2");

        var settings = new SettingsStore(Path.Combine(Data, "settings"));
        var registry = new HotkeyRegistry(library, settings);
        var registrar = new HotkeyServiceTests.FakeRegistrar();
        registrar.TakenByOtherApps.Add(KeyChord.Parse("F12"));

        var model = new HotkeyDialogModel(HotkeyOwner.ForClip(bruh.Id, bruh.Name), KeyChord.Parse("Num2"), registry, registrar);
        Assert.Equal("Num2", model.DisplayText);
        Assert.True(model.CanSave);
        Assert.Null(model.ErrorMessage);

        // Clip conflict disables Save
        Assert.True(model.Press(HotkeyModifiers.None, HotkeyKey.Num1));
        Assert.False(model.CanSave);
        Assert.Equal("Num1 used by Airhorn. Use another key.", model.ErrorMessage);

        // Other app conflict disables Save
        Assert.True(model.Press(HotkeyModifiers.None, HotkeyKey.F12));
        Assert.False(model.CanSave);
        Assert.Equal("F12 is used by another app. Use another key.", model.ErrorMessage);

        // Global key conflict disables Save
        Assert.True(model.Press(HotkeyModifiers.None, HotkeyKey.Pause));
        Assert.False(model.CanSave);
        Assert.Equal("Pause used by Stop all sounds. Use another key.", model.ErrorMessage);

        // Free key clears error and enables Save
        Assert.True(model.Press(HotkeyModifiers.Control, HotkeyKey.Num3));
        Assert.True(model.CanSave);
        Assert.Null(model.ErrorMessage);
        Assert.Equal("Ctrl+Num3", model.DisplayText);

        // Backspace clears the hotkey
        model.Clear();
        Assert.Null(model.Chord);
        Assert.Equal("", model.DisplayText);
        Assert.True(model.CanSave);

        // Esc cancels and restores initial chord
        model.Cancel();
        Assert.True(model.IsCancelled);
        Assert.Equal(KeyChord.Parse("Num2"), model.Chord);
    }

    [Fact]
    public async Task Keeping_own_registered_key_does_not_collide_with_self()
    {
        var library = LoadedLibrary();
        await library.ImportAsync([SourceFile("Airhorn.mp3")]);
        var airhorn = library.Clips[0];
        library.SetHotkey(airhorn.Id, "Num1");

        var settings = new SettingsStore(Path.Combine(Data, "settings"));
        var registry = new HotkeyRegistry(library, settings);
        var registrar = new HotkeyServiceTests.FakeRegistrar();
        registrar.TryRegister(10, KeyChord.Parse("Num1"));

        var model = new HotkeyDialogModel(HotkeyOwner.ForClip(airhorn.Id, airhorn.Name), KeyChord.Parse("Num1"), registry, registrar);

        Assert.True(model.Press(HotkeyModifiers.None, HotkeyKey.Num1));
        Assert.True(model.CanSave);
        Assert.Null(model.ErrorMessage);
    }
}
