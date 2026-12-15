namespace Qound.Core.Audio;

/// <summary>The exact device wording from the behaviour spec.</summary>
public static class AudioMessages
{
    /// <summary>No output device, or none could be opened (Q37). Qound still opens; clips don't play.</summary>
    public const string NoSpeaker = "No speaker found. Plug one in or check Windows sound settings.";
}
