using Qound.Core.Hotkeys;
using Qound.Core.Settings;
using Qound.Tests.Library;

namespace Qound.Tests.Hotkeys;

public sealed class HotkeyRegistryTests : LibraryFixture
{
    [Fact]
    public async Task Free_chord_is_free_and_conflicts_name_the_owner()
    {
        var library = LoadedLibrary();
        await library.ImportAsync([SourceFile("Airhorn.mp3"), SourceFile("Bruh.mp3")]);
        var airhorn = library.Clips[0];
        var bruh = library.Clips[1];
        library.SetHotkey(airhorn.Id, "Num1");

        var settings = new SettingsStore(Path.Combine(Data, "settings"));
        var registry = new HotkeyRegistry(library, settings);

        Assert.True(registry.Check(KeyChord.Parse("Num2"), HotkeyOwner.ForClip(bruh.Id, bruh.Name)).IsFree);

        var clipConflict = registry.Check(KeyChord.Parse("Num1"), HotkeyOwner.ForClip(bruh.Id, bruh.Name));
        Assert.Equal(HotkeyConflictKind.UsedByClip, clipConflict.Kind);
        Assert.Equal("Airhorn used by Airhorn. Use another key.".Replace("Airhorn used", "Num1 used"), clipConflict.FormatError("Num1"));

        var actionConflict = registry.Check(KeyChord.Parse("Pause"), HotkeyOwner.ForClip(bruh.Id, bruh.Name));
        Assert.Equal(HotkeyConflictKind.UsedByAction, actionConflict.Kind);
        Assert.Equal("Pause used by Stop all sounds. Use another key.", actionConflict.FormatError("Pause"));

        Assert.True(registry.Check(KeyChord.Parse("Num1"), HotkeyOwner.ForClip(airhorn.Id, airhorn.Name)).IsFree);
        Assert.True(registry.Check(KeyChord.Parse("Pause"), HotkeyOwner.ForAction(HotkeyAction.StopAll)).IsFree);
    }
}
