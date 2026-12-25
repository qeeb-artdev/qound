using Qound.Core.Hotkeys;

namespace Qound.Tests.Hotkeys;

public sealed class KeyChordTests
{
    [Theory]
    [InlineData("Pause", HotkeyModifiers.None, HotkeyKey.Pause)]
    [InlineData("Scroll Lock", HotkeyModifiers.None, HotkeyKey.ScrollLock)]
    [InlineData("Ctrl+Alt+Q", HotkeyModifiers.Control | HotkeyModifiers.Alt, HotkeyKey.Q)]
    [InlineData("Num1", HotkeyModifiers.None, HotkeyKey.Num1)]
    [InlineData("Ctrl+Num1", HotkeyModifiers.Control, HotkeyKey.Num1)]
    [InlineData("Ctrl+Shift+F10", HotkeyModifiers.Control | HotkeyModifiers.Shift, HotkeyKey.F10)]
    public void Parse_and_format_round_trip_for_default_and_chip_keys(
        string text,
        HotkeyModifiers expectedMods,
        HotkeyKey expectedKey)
    {
        var chord = KeyChord.Parse(text);

        Assert.Equal(expectedMods, chord.Modifiers);
        Assert.Equal(expectedKey, chord.Key);
        Assert.Equal(text, chord.ToString());
        Assert.Equal(chord, KeyChord.Parse(chord.ToString()));
    }

    [Fact]
    public void Ctrl_cancel_normalizes_to_ctrl_pause()
    {
        var chord = KeyChord.TryFromVirtualKey(HotkeyModifiers.Control, (int)HotkeyKey.Cancel);

        Assert.NotNull(chord);
        Assert.Equal(HotkeyKey.Pause, chord.Value.Key);
        Assert.Equal("Ctrl+Pause", chord.Value.ToString());
    }

    [Theory]
    [InlineData(HotkeyKey.Control)]
    [InlineData(HotkeyKey.Shift)]
    [InlineData(HotkeyKey.Alt)]
    [InlineData(HotkeyKey.LeftWin)]
    [InlineData(HotkeyKey.RightControl)]
    public void Modifier_only_chord_is_refused(HotkeyKey modifierKey)
    {
        Assert.False(KeyChord.IsAllowed(modifierKey));
        Assert.Null(KeyChord.TryFromVirtualKey(HotkeyModifiers.Control, (int)modifierKey));
        Assert.Throws<ArgumentException>(() => new KeyChord(HotkeyModifiers.None, modifierKey));
    }

    [Theory]
    [InlineData(HotkeyKey.Escape, "Escape")]
    [InlineData(HotkeyKey.Backspace, "Backspace")]
    public void Esc_and_backspace_cannot_be_hotkeys(HotkeyKey key, string text)
    {
        Assert.False(KeyChord.IsAllowed(key));
        Assert.Null(KeyChord.TryFromVirtualKey(HotkeyModifiers.None, (int)key));
        Assert.False(KeyChord.TryParse(text, out _));
        Assert.False(KeyChord.TryParse($"Ctrl+{text}", out _));
    }
}
