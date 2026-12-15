using Qound.Core.Library;
using Qound.Core.Presentation;

namespace Qound.App.Library;

/// <summary>One clip tile: what it shows, from an immutable <see cref="Clip"/>.</summary>
public sealed class ClipTileViewModel(Clip clip)
{
    public Clip Clip { get; } = clip;

    public Guid Id => Clip.Id;

    public string Name => Clip.Name;

    public IReadOnlyList<byte> Peaks => Clip.Waveform.Peaks;

    /// <summary>"0:02", or empty while the length is unknown.</summary>
    public string DurationText => Clip.Duration is { } duration ? TimeText.Clip(duration) : "";

    /// <summary>"Over 10 minutes" for long clips (Q20), else empty.</summary>
    public string LongNote => Clip.IsLong ? "Over 10 minutes" : "";

    public bool HasHotkey => Clip.Hotkey is not null;

    public string HotkeyText => Clip.Hotkey ?? "no key";

    public bool HasBadge => Clip.IsMissing || Clip.CannotPlay;

    public string BadgeText => Clip.IsMissing ? "File missing" : Clip.CannotPlay ? "Can't be played" : "";
}
