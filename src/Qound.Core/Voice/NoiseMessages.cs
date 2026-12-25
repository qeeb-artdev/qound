using Qound.Core.Settings;

namespace Qound.Core.Voice;

/// <summary>Exact noise cancellation messages from the behaviour spec and Q29/Q30.</summary>
public static class NoiseMessages
{
    public const string HighQualityDelayNote = "Adds about 40 ms of delay to your voice.";
    public const string HighQualityTooHeavy = "High quality noise cancellation was too heavy for this PC, so Qound switched to Standard.";

    public static string DisplayName(NoiseCancellation level) => level switch
    {
        NoiseCancellation.Off => "NC Off",
        NoiseCancellation.Standard => "Standard",
        NoiseCancellation.HighQuality => "High quality",
        _ => "NC Off",
    };

    /// <summary>"&lt;level that failed&gt; is down, changed to &lt;level now used&gt;." (Q29)</summary>
    public static string LevelDown(NoiseCancellation failed, NoiseCancellation nowUsed) =>
        $"{DisplayName(failed)} is down, changed to {DisplayName(nowUsed)}.";
}
