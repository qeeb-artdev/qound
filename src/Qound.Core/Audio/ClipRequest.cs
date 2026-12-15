namespace Qound.Core.Audio;

/// <summary>What to play: a file, the name to show in messages, and the clip volume.</summary>
/// <param name="Path">Full path of the sound file (Qound's own copy in %AppData%\Qound\Sounds).</param>
/// <param name="Name">The clip name, used in the "can't be played" message.</param>
/// <param name="Volume">Clip volume from 0 to 1.5 (0 to 150%). Default 1 (100%).</param>
public sealed record ClipRequest(string Path, string Name, float Volume = 1f)
{
    /// <summary>The highest clip volume, 150%.</summary>
    public const float MaxVolume = 1.5f;
}
