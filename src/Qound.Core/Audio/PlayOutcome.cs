namespace Qound.Core.Audio;

/// <summary>Why a clip did not start.</summary>
public enum PlayError
{
    /// <summary>It started.</summary>
    None,

    /// <summary>The file is gone (deleted outside Qound).</summary>
    FileMissing,

    /// <summary>The file exists but cannot be decoded.</summary>
    CannotDecode,

    /// <summary>No speaker output is open (Q37).</summary>
    NoSpeaker,
}

/// <summary>The result of asking to play a clip. Playing never throws for a bad clip.</summary>
/// <param name="Playback">The playing clip, or null if it did not start.</param>
/// <param name="Error">Why it did not start, or <see cref="PlayError.None"/>.</param>
/// <param name="Message">The exact message to show the user when it did not start, or null.</param>
/// <param name="VirtualMicMissing">True if the clip played to the Speaker only because CABLE Input was not found.</param>
public sealed record PlayOutcome(ClipPlayback? Playback, PlayError Error, string? Message, bool VirtualMicMissing)
{
    public bool Started => Playback is not null;

    /// <summary>
    /// True when the press stopped the clip instead of playing it (the "Stop it" rule). Not an error: nothing to show.
    /// </summary>
    public bool StoppedPlaying { get; init; }
}

/// <summary>The exact wording from the behaviour spec.</summary>
public static class ClipMessages
{
    public const string FileMissing = "File missing. Remove it or add it again.";

    public static string CannotDecode(string clipName) => $"{clipName} can't be played. The file may be damaged.";
}
