namespace Qound.Core.Settings;

/// <summary>What happens when a clip that is playing is pressed again ("When a playing clip is pressed again").</summary>
public enum PlayingClipRule
{
    /// <summary>Restart it. The default.</summary>
    Restart,

    /// <summary>Stop it.</summary>
    Stop,

    /// <summary>Play another copy on top.</summary>
    Overlap,
}
