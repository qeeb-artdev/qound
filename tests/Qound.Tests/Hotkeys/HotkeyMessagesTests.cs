using Qound.Core.Hotkeys;

namespace Qound.Tests.Hotkeys;

public sealed class HotkeyMessagesTests
{
    [Fact]
    public void Exact_conflict_messages_match_behaviour_spec_and_Q11()
    {
        Assert.Equal("Num1 used by Airhorn. Use another key.", HotkeyMessages.UsedByClip("Num1", "Airhorn"));
        Assert.Equal("Pause used by Stop all sounds. Use another key.", HotkeyMessages.UsedByAction("Pause", HotkeyAction.StopAll));
        Assert.Equal("Scroll Lock used by Turn hotkeys off and on. Use another key.", HotkeyMessages.UsedByAction("Scroll Lock", HotkeyAction.ToggleHotkeys));
        Assert.Equal("Ctrl+Alt+Q used by Open Qound. Use another key.", HotkeyMessages.UsedByAction("Ctrl+Alt+Q", HotkeyAction.OpenQound));
        Assert.Equal("F12 is used by another app. Use another key.", HotkeyMessages.UsedByOtherApp("F12"));
    }
}
