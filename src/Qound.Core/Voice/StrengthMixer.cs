namespace Qound.Core.Voice;

/// <summary>
/// Mixes processed and original voice: <c>output = strength * processed + (1 - strength) * delayedOriginal</c>.
/// Delays the original copy by the suppressor's latency first so both copies stay time-aligned (no comb filtering),
/// and adds a tiny constant offset to prevent CPU-slowing denormals. Zero allocations in <see cref="Mix"/>.
/// </summary>
public sealed class StrengthMixer
{
    private const float AntiDenormal = 1e-20f;

    private readonly float[] delayLine;
    private readonly int latencySamples;
    private int writeIndex;

    public StrengthMixer(int latencySamples)
    {
        this.latencySamples = Math.Max(0, latencySamples);
        delayLine = this.latencySamples > 0 ? new float[this.latencySamples] : [];
    }

    public int LatencySamples => latencySamples;

    public void Mix(ReadOnlySpan<float> original, ReadOnlySpan<float> processed, Span<float> output, float strength)
    {
        var wet = Math.Clamp(strength, 0f, 1f);
        var dry = 1f - wet;

        if (latencySamples == 0)
        {
            for (var i = 0; i < original.Length; i++)
            {
                output[i] = (processed[i] * wet) + (original[i] * dry) + AntiDenormal;
            }

            return;
        }

        var line = delayLine;
        var len = latencySamples;
        var idx = writeIndex;
        for (var i = 0; i < original.Length; i++)
        {
            var delayedOriginal = line[idx];
            line[idx] = original[i];
            idx++;
            if (idx == len)
            {
                idx = 0;
            }

            output[i] = (processed[i] * wet) + (delayedOriginal * dry) + AntiDenormal;
        }

        writeIndex = idx;
    }

    public void Reset()
    {
        Array.Clear(delayLine);
        writeIndex = 0;
    }
}
