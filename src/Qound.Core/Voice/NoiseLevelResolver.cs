using Qound.Core.Settings;

namespace Qound.Core.Voice;

/// <summary>Result of resolving the user's chosen noise cancellation level against available native libraries (Q29/Q30).</summary>
public sealed record NoiseLevelResolution(
    NoiseCancellation EffectiveLevel,
    string? Message,
    IReadOnlySet<NoiseCancellation> UnavailableLevels);

/// <summary>
/// Pure noise cancellation fallback rules (Q29, Q30):
/// Standard down uses High quality (or NC Off if High quality is also down / not shipped);
/// High quality down uses Standard (or NC Off if Standard is also down);
/// both down use NC Off. Unavailable levels are reported for greying out in Mixer, Settings &gt; Mic, and tray.
/// </summary>
public static class NoiseLevelResolver
{
    public static NoiseLevelResolution Resolve(
        NoiseCancellation chosen,
        bool standardAvailable,
        bool highQualityAvailable)
    {
        var unavailable = new HashSet<NoiseCancellation>();
        if (!standardAvailable)
        {
            unavailable.Add(NoiseCancellation.Standard);
        }

        if (!highQualityAvailable)
        {
            unavailable.Add(NoiseCancellation.HighQuality);
        }

        if (chosen == NoiseCancellation.Off)
        {
            return new NoiseLevelResolution(NoiseCancellation.Off, null, unavailable);
        }

        if (chosen == NoiseCancellation.Standard)
        {
            if (standardAvailable)
            {
                return new NoiseLevelResolution(NoiseCancellation.Standard, null, unavailable);
            }

            var fallback = highQualityAvailable ? NoiseCancellation.HighQuality : NoiseCancellation.Off;
            return new NoiseLevelResolution(fallback, NoiseMessages.LevelDown(NoiseCancellation.Standard, fallback), unavailable);
        }

        // HighQuality chosen
        if (highQualityAvailable)
        {
            return new NoiseLevelResolution(NoiseCancellation.HighQuality, null, unavailable);
        }

        var hqFallback = standardAvailable ? NoiseCancellation.Standard : NoiseCancellation.Off;
        return new NoiseLevelResolution(hqFallback, NoiseMessages.LevelDown(NoiseCancellation.HighQuality, hqFallback), unavailable);
    }
}
