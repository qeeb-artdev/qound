namespace Qound.Core.Meters;

/// <summary>
/// Lock-free peak level tracker: written on an audio thread and read + reset by the UI timer. Never allocates.
/// </summary>
public sealed class PeakMeter
{
    private float peak;

    public void Record(ReadOnlySpan<float> samples)
    {
        var max = 0f;
        for (var i = 0; i < samples.Length; i++)
        {
            var abs = MathF.Abs(samples[i]);
            if (abs > max)
            {
                max = abs;
            }
        }

        RecordPeak(max);
    }

    public void RecordPeak(float value)
    {
        if (value <= 0f)
        {
            return;
        }

        while (true)
        {
            var seen = Volatile.Read(ref peak);
            if (value <= seen)
            {
                return;
            }

            if (Interlocked.CompareExchange(ref peak, value, seen) == seen)
            {
                return;
            }
        }
    }

    /// <summary>Returns the largest peak since the last call and resets it to 0.</summary>
    public float Take() => Interlocked.Exchange(ref peak, 0f);
}
