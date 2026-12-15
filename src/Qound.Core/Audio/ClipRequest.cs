namespace Qound.Core.Audio;

/// <summary>What to play: a file, the name to show in messages, the clip volume, and which clip it is.</summary>
/// <param name="Path">Full path of the sound file (Qound's own copy in %AppData%\Qound\Sounds).</param>
/// <param name="Name">The clip name, used in the "can't be played" message.</param>
/// <param name="Volume">Clip volume from 0 to 1.5 (0 to 150%). Default 1 (100%).</param>
public sealed record ClipRequest(string Path, string Name, float Volume = 1f)
{
    /// <summary>The highest clip volume, 150%.</summary>
    public const float MaxVolume = 1.5f;

    /// <summary>
    /// The library clip this plays, so pressing a clip that is playing follows the "pressed again" rule. Guid.Empty (the
    /// default) means no clip, such as a test sound; the rule never applies to it.
    /// </summary>
    public Guid ClipId { get; init; }
}
