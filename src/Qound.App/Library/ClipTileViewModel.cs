using CommunityToolkit.Mvvm.ComponentModel;
using Qound.Core.Hotkeys;
using Qound.Core.Library;
using Qound.Core.Presentation;

namespace Qound.App.Library;

/// <summary>
/// One clip tile: mirrors an immutable <see cref="Clip"/> plus transient UI state (playing progress, inline rename,
/// and drag-reorder highlight).
/// </summary>
public sealed partial class ClipTileViewModel : ObservableObject
{
    [ObservableProperty]
    private bool isPlaying;

    [ObservableProperty]
    private double playbackProgress;

    [ObservableProperty]
    private string displayDurationText;

    [ObservableProperty]
    private bool isRenaming;

    [ObservableProperty]
    private string draftName;

    [ObservableProperty]
    private bool isDropTarget;

    [ObservableProperty]
    private int volumePercent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HotkeyToolTip))]
    private bool isHotkeyConflicted;

    public ClipTileViewModel(Clip clip)
    {
        Clip = clip;
        draftName = clip.Name;
        volumePercent = clip.VolumePercent;
        displayDurationText = clip.Duration is { } duration ? TimeText.Clip(duration) : "";
    }

    public Clip Clip { get; }

    public Guid Id => Clip.Id;

    public string Name => Clip.Name;

    public IReadOnlyList<byte> Peaks => Clip.Waveform.Peaks;

    /// <summary>"0:02", or empty while the length is unknown.</summary>
    public string DurationText => Clip.Duration is { } duration ? TimeText.Clip(duration) : "";

    /// <summary>"Over 10 minutes" for long clips (Q20), else empty.</summary>
    public string LongNote => Clip.IsLong ? "Over 10 minutes" : "";

    public bool HasHotkey => Clip.Hotkey is not null;

    public string HotkeyText => Clip.Hotkey ?? "no key";

    public string? HotkeyToolTip => IsHotkeyConflicted && Clip.Hotkey is { } key
        ? HotkeyMessages.UsedByOtherApp(key)
        : null;

    public bool HasBadge => Clip.IsMissing || Clip.CannotPlay;

    public string BadgeText => Clip.IsMissing ? "File missing" : Clip.CannotPlay ? "Can't be played" : "";

    public void UpdatePlayback(bool playing, double progress, string? playingTimeText)
    {
        IsPlaying = playing;
        PlaybackProgress = playing ? progress : 0d;
        DisplayDurationText = playing && !string.IsNullOrEmpty(playingTimeText)
            ? playingTimeText
            : DurationText;
    }
}
