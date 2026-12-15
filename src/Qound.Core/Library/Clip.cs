using System.Text.Json.Serialization;

namespace Qound.Core.Library;

/// <summary>
/// One clip in the library: Qound's copy of a sound in the Sounds folder, and what is shown on its tile. Immutable;
/// change it with <c>clip with { ... }</c>. A field missing from an older library.json keeps the default written here.
/// </summary>
public sealed record Clip
{
    public const int DefaultVolumePercent = 100;

    public const int MaxVolumePercent = 150;

    /// <summary>Clips longer than this show the "Over 10 minutes" note.</summary>
    public static readonly TimeSpan LongClipLength = TimeSpan.FromMinutes(10);

    /// <summary>Identifies the clip. The file name does not, because names may repeat.</summary>
    public Guid Id { get; init; }

    /// <summary>The name shown on the tile. Two clips may share a name.</summary>
    public string Name { get; init; } = "";

    /// <summary>The plain file name of Qound's copy inside the Sounds folder, for example "Airhorn.mp3".</summary>
    public string FileName { get; init; } = "";

    /// <summary>The clip's own volume, 0 to 150%, applied on top of Personal and Others.</summary>
    public int VolumePercent { get; init; } = DefaultVolumePercent;

    /// <summary>The clip's hotkey as shown on its key chip, for example "Ctrl+Num1". Null when it has none.</summary>
    public string? Hotkey { get; init; }

    /// <summary>How long the clip plays. Null when unknown (a rebuilt library, until the clip is probed again).</summary>
    public TimeSpan? Duration { get; init; }

    /// <summary>The tile waveform. Empty when unknown.</summary>
    public Waveform Waveform { get; init; } = Waveform.Empty;

    /// <summary>When the clip was added to the library.</summary>
    public DateTimeOffset AddedAt { get; init; }

    /// <summary>In memory only: Qound's copy is no longer in the Sounds folder. Never saved.</summary>
    [JsonIgnore]
    public bool IsMissing { get; init; }

    /// <summary>In memory only: the copy could not be decoded. Never saved; checked again at the next play.</summary>
    [JsonIgnore]
    public bool CannotPlay { get; init; }

    /// <summary>True when the clip is known to be over 10 minutes.</summary>
    [JsonIgnore]
    public bool IsLong => Duration > LongClipLength;
}
