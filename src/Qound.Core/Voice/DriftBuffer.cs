using Qound.Core.Audio;

namespace Qound.Core.Voice;

/// <summary>
/// Lock-free single-producer / single-consumer ring buffer with an adaptive fractional resampler between the voice
/// thread and the CABLE Input render thread. Holds buffer fill near <see cref="TargetFillSamples"/> despite clock
/// drift between mic hardware and VB-CABLE (tested at ±0.05% over 10 simulated minutes), with zero allocations in
/// <see cref="Write"/> and <see cref="Read"/>.
/// </summary>
public sealed class DriftBuffer
{
    private const int CapacityMask = 16383; // 16,384 samples (~341 ms at 48 kHz), power of two
    private const int Capacity = CapacityMask + 1;
    private const double MinRatio = 0.995d;
    private const double MaxRatio = 1.005d;
    private const double ProportionalGain = 0.000015d; // gentle pull toward target without audible pitch shift
    private const int MaxDriftSamples = AudioFormat.EngineRate * 30 / 1000; // ±30 ms large-error clamp

    private readonly float[] ring = new float[Capacity];
    private long writePos;
    private long readPos;
    private double fractionalPos;
    private double smoothedFill;
    private double currentRatio = 1.0d;
    private bool prefilled;
    private float lastSample;
    private int targetFillSamples;

    public DriftBuffer(int targetFillMs = 10)
    {
        targetFillSamples = Math.Max(48, AudioFormat.EngineRate * targetFillMs / 1000);
        smoothedFill = targetFillSamples;
    }

    public int TargetFillSamples
    {
        get => Volatile.Read(ref targetFillSamples);
        set => Volatile.Write(ref targetFillSamples, Math.Max(48, value));
    }

    /// <summary>Current buffered mono samples (approximate, lock-free).</summary>
    public int FillSamples => (int)Math.Max(0, Volatile.Read(ref writePos) - Volatile.Read(ref readPos));

    public double FillMs => FillSamples * 1000d / AudioFormat.EngineRate;

    public double CurrentRatio => Volatile.Read(ref currentRatio);

    /// <summary>Writes mono 48 kHz samples from the voice thread. Never allocates.</summary>
    public void Write(ReadOnlySpan<float> samples)
    {
        var w = Volatile.Read(ref writePos);
        var r = Volatile.Read(ref readPos);
        var free = Capacity - (int)(w - r);
        if (samples.Length > free)
        {
            // Overflow guard: keep the newest audio so delay never grows unbounded.
            var drop = samples.Length - free;
            r += drop;
            Volatile.Write(ref readPos, r);
        }

        for (var i = 0; i < samples.Length; i++)
        {
            ring[(int)(w & CapacityMask)] = samples[i];
            w++;
        }

        Volatile.Write(ref writePos, w);
    }

    /// <summary>
    /// Reads exactly <paramref name="destination"/>.Length mono 48 kHz samples on the render thread using adaptive
    /// resampling. Never allocates.
    /// </summary>
    public int Read(Span<float> destination)
    {
        if (destination.IsEmpty)
        {
            return 0;
        }

        var target = Volatile.Read(ref targetFillSamples);
        var w = Volatile.Read(ref writePos);
        var r = Volatile.Read(ref readPos);
        var available = (int)(w - r);
        var neededForPrefill = target + destination.Length + 2;

        if (!prefilled)
        {
            if (available < neededForPrefill)
            {
                destination.Clear();
                return destination.Length;
            }

            prefilled = true;
            smoothedFill = available - destination.Length;
        }

        // Large-error recovery (sleep, capture hiccup, device switch): jump back near target once.
        var postReadAvailable = available - destination.Length;
        if (postReadAvailable > target + MaxDriftSamples)
        {
            var trim = postReadAvailable - target;
            r += trim;
            Volatile.Write(ref readPos, r);
            available -= trim;
            postReadAvailable = target;
            smoothedFill = target;
            fractionalPos = 0d;
        }

        // Smooth post-read fill over ~1 second and adjust ratio within ±0.5%.
        smoothedFill += (postReadAvailable - smoothedFill) * 0.02d;
        var error = smoothedFill - target;
        var ratio = Math.Clamp(1.0d + error * ProportionalGain, MinRatio, MaxRatio);
        Volatile.Write(ref currentRatio, ratio);

        var produced = 0;
        while (produced < destination.Length)
        {
            var idx0 = r + (long)fractionalPos;
            var idx1 = idx0 + 1;
            if (idx1 >= w)
            {
                // Capture gap / underrun: decay smoothly to silence and wait for prefill to recover cleanly.
                var sample = lastSample;
                for (var i = produced; i < destination.Length; i++)
                {
                    sample *= 0.9f;
                    destination[i] = sample;
                }

                lastSample = sample;
                r = w;
                fractionalPos = 0d;
                prefilled = false;
                Volatile.Write(ref readPos, r);
                return destination.Length;
            }

            var frac = (float)(fractionalPos - Math.Floor(fractionalPos));
            var s0 = ring[(int)(idx0 & CapacityMask)];
            var s1 = ring[(int)(idx1 & CapacityMask)];
            var value = s0 + (s1 - s0) * frac;
            destination[produced++] = value;
            lastSample = value;
            fractionalPos += ratio;

            var advance = (long)fractionalPos;
            if (advance > 0)
            {
                r += advance;
                fractionalPos -= advance;
            }
        }

        Volatile.Write(ref readPos, r);
        return destination.Length;
    }

    public void Clear()
    {
        var w = Volatile.Read(ref writePos);
        Volatile.Write(ref readPos, w);
        fractionalPos = 0d;
        prefilled = false;
        lastSample = 0f;
        smoothedFill = TargetFillSamples;
        Volatile.Write(ref currentRatio, 1.0d);
    }
}
