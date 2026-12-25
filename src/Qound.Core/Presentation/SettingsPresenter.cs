using Qound.Core.Hotkeys;
using Qound.Core.Settings;
using Qound.Core.Storage;
using Qound.Core.Voice;

namespace Qound.Core.Presentation;

/// <summary>
/// Plain C# state for the six Settings sections (frames 20 to 25): maps choices to exact spec labels, applies toggles
/// immediately and sliders via debounced saves (Q25), surfaces save errors (Q39), and reflects external changes
/// (tray, hotkey, CPU fallback) immediately.
/// </summary>
public sealed class SettingsPresenter : IDisposable
{
    private readonly SettingsStore settings;
    private readonly MessageQueue messages;
    private readonly object gate = new();
    private HashSet<NoiseCancellation> unavailableNoiseLevels = [];
    private bool micAccessUnavailable;

    public SettingsPresenter(SettingsStore settings, MessageQueue messages, string? soundsFolder = null)
    {
        this.settings = settings;
        this.messages = messages;
        SoundsFolder = soundsFolder ?? AppPaths.SoundsFolder;
        settings.Changed += OnSettingsChanged;
        settings.DeferredSaveFailed += OnDeferredSaveFailed;
    }

    public event EventHandler? Changed;

    public string SoundsFolder { get; }

    // General (frame 20)
    public bool StartWithWindows => settings.Current.StartWithWindows;

    public bool CloseToTray => settings.Current.CloseToTray;

    public bool CheckForUpdates => settings.Current.CheckForUpdates;

    // Audio (frame 21)
    public PlayingClipRule PlayingClipRule => settings.Current.PlayingClipRule;

    // Mic (frame 22)
    public NoiseCancellation NoiseCancellation => settings.Current.NoiseCancellation;

    public int NoiseStrength => settings.Current.NoiseStrength;

    public string HighQualityDelayNote => NoiseMessages.HighQualityDelayNote;

    public bool MicAccessUnavailable => micAccessUnavailable;

    // Hotkeys (frame 23)
    public bool HotkeysOn => settings.Current.HotkeysOn;

    public string StopAllKey => settings.Current.StopAllKey;

    public string ToggleHotkeysKey => settings.Current.ToggleHotkeysKey;

    public string OpenQoundKey => settings.Current.OpenQoundKey;

    public static string PlayingClipRuleLabel(PlayingClipRule rule) => rule switch
    {
        PlayingClipRule.Restart => "Restart it",
        PlayingClipRule.Stop => "Stop it",
        PlayingClipRule.Overlap => "Play another copy on top",
        _ => "Restart it",
    };

    public static string ActionLabel(HotkeyAction action) => HotkeyMessages.ActionLabel(action);

    public bool IsNoiseLevelAvailable(NoiseCancellation level)
    {
        lock (gate)
        {
            return !unavailableNoiseLevels.Contains(level);
        }
    }

    public void SetUnavailableNoiseLevels(IEnumerable<NoiseCancellation> levels)
    {
        lock (gate)
        {
            var next = levels.ToHashSet();
            if (unavailableNoiseLevels.SetEquals(next))
            {
                return;
            }

            unavailableNoiseLevels = next;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetMicAccessUnavailable(bool unavailable)
    {
        if (micAccessUnavailable == unavailable)
        {
            return;
        }

        micAccessUnavailable = unavailable;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool SetStartWithWindows(bool value) => SaveImmediate(s => s with { StartWithWindows = value });

    public bool SetCloseToTray(bool value) => SaveImmediate(s => s with { CloseToTray = value });

    public bool SetCheckForUpdates(bool value) => SaveImmediate(s => s with { CheckForUpdates = value });

    public bool SetPlayingClipRule(PlayingClipRule rule) => SaveImmediate(s => s with { PlayingClipRule = rule });

    public bool SetNoiseCancellation(NoiseCancellation level)
    {
        if (!IsNoiseLevelAvailable(level))
        {
            return false;
        }

        return SaveImmediate(s => s with { NoiseCancellation = level });
    }

    public void SetNoiseStrength(int percent) =>
        settings.UpdateDeferred(s => s with { NoiseStrength = percent });

    public bool SetHotkeysOn(bool on) => SaveImmediate(s => s with { HotkeysOn = on });

    public bool SetGlobalHotkey(HotkeyAction action, string? keyText)
    {
        var text = string.IsNullOrWhiteSpace(keyText) ? "" : keyText.Trim();
        return action switch
        {
            HotkeyAction.StopAll => SaveImmediate(s => s with { StopAllKey = text }),
            HotkeyAction.ToggleHotkeys => SaveImmediate(s => s with { ToggleHotkeysKey = text }),
            HotkeyAction.OpenQound => SaveImmediate(s => s with { OpenQoundKey = text }),
            _ => false,
        };
    }

    public void Dispose()
    {
        settings.Changed -= OnSettingsChanged;
        settings.DeferredSaveFailed -= OnDeferredSaveFailed;
    }

    private bool SaveImmediate(Func<QoundSettings, QoundSettings> change)
    {
        try
        {
            return settings.Update(change);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            messages.ShowError(StorageMessages.NotSaved);
            Changed?.Invoke(this, EventArgs.Empty);
            return false;
        }
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e) =>
        Changed?.Invoke(this, EventArgs.Empty);

    private void OnDeferredSaveFailed(object? sender, Exception e) =>
        messages.ShowError(StorageMessages.NotSaved);
}
