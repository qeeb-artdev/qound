namespace Qound.Core.Hotkeys;

/// <summary>Exact hotkey conflict wording from the behaviour spec and Q11.</summary>
public static class HotkeyMessages
{
    public static string ActionLabel(HotkeyAction action) => action switch
    {
        HotkeyAction.StopAll => "Stop all sounds",
        HotkeyAction.ToggleHotkeys => "Turn hotkeys off and on",
        HotkeyAction.OpenQound => "Open Qound",
        _ => throw new ArgumentOutOfRangeException(nameof(action)),
    };

    /// <summary>"&lt;key&gt; used by &lt;Clip&gt;. Use another key."</summary>
    public static string UsedByClip(string key, string clipName) => $"{key} used by {clipName}. Use another key.";

    /// <summary>"&lt;key&gt; used by Stop all sounds. Use another key." (and Toggle / Open Qound).</summary>
    public static string UsedByAction(string key, HotkeyAction action) =>
        $"{key} used by {ActionLabel(action)}. Use another key.";

    /// <summary>"&lt;key&gt; is used by another app. Use another key."</summary>
    public static string UsedByOtherApp(string key) => $"{key} is used by another app. Use another key.";
}
