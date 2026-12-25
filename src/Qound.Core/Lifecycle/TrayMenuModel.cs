using Qound.Core.Settings;

namespace Qound.Core.Lifecycle;

public enum TrayItemKind
{
    OpenQound,
    StopAllSounds,
    ToggleHotkeys,
    NoiseCancellation,
    Quit,
}

public sealed record TrayNoiseOption(NoiseCancellation Level, string Label, bool IsSelected, bool IsEnabled);

public sealed record TrayMenuItemModel(
    TrayItemKind Kind,
    string Label,
    IReadOnlyList<TrayNoiseOption>? SubItems = null);

/// <summary>
/// Pure tray icon and right-click menu state (frame 19, Q8, Q28):
/// 5 items in exact order: Open Qound, Stop all sounds, Pause/Resume hotkeys, Noise cancellation: &lt;level&gt;, Quit.
/// Uses the dimmed tray icon and tooltip "Qound · Hotkeys off" while clip hotkeys are off.
/// </summary>
public sealed record TrayMenuModel(
    IReadOnlyList<TrayMenuItemModel> Items,
    bool UseDimmedIcon,
    string Tooltip)
{
    public const string NormalTooltip = "Qound";
    public const string HotkeysOffTooltip = "Qound · Hotkeys off";

    public static TrayMenuModel Build(
        bool hotkeysOn,
        NoiseCancellation effectiveNoiseLevel,
        IReadOnlySet<NoiseCancellation>? unavailableNoiseLevels = null)
    {
        var down = unavailableNoiseLevels ?? new HashSet<NoiseCancellation>();
        var levelText = NoiseLabel(effectiveNoiseLevel);

        var noiseOptions = new TrayNoiseOption[]
        {
            new(NoiseCancellation.Off, "Off", effectiveNoiseLevel == NoiseCancellation.Off, IsEnabled: true),
            new(NoiseCancellation.Standard, "Standard", effectiveNoiseLevel == NoiseCancellation.Standard, IsEnabled: !down.Contains(NoiseCancellation.Standard)),
            new(NoiseCancellation.HighQuality, "High quality", effectiveNoiseLevel == NoiseCancellation.HighQuality, IsEnabled: !down.Contains(NoiseCancellation.HighQuality)),
        };

        var items = new TrayMenuItemModel[]
        {
            new(TrayItemKind.OpenQound, "Open Qound"),
            new(TrayItemKind.StopAllSounds, "Stop all sounds"),
            new(TrayItemKind.ToggleHotkeys, hotkeysOn ? "Pause hotkeys" : "Resume hotkeys"),
            new(TrayItemKind.NoiseCancellation, $"Noise cancellation: {levelText}", noiseOptions),
            new(TrayItemKind.Quit, "Quit"),
        };

        return new TrayMenuModel(
            items,
            UseDimmedIcon: !hotkeysOn,
            Tooltip: hotkeysOn ? NormalTooltip : HotkeysOffTooltip);
    }

    private static string NoiseLabel(NoiseCancellation level) => level switch
    {
        NoiseCancellation.Off => "Off",
        NoiseCancellation.Standard => "Standard",
        NoiseCancellation.HighQuality => "High quality",
        _ => "Standard",
    };
}
