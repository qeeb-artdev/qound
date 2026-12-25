using System.Diagnostics;
using Qound.Core.Settings;

namespace Qound.Core.Voice;

/// <summary>
/// Switches between Off, Standard, and High quality noise cancellation on the voice thread strictly between 480-sample
/// (10 ms) frames, applying a smooth 10 ms linear crossfade so mode changes never click. Zero per-frame allocations.
/// </summary>
public sealed class NoiseModeSwitcher : IDisposable
{
    private readonly INoiseSuppressor? standard;
    private readonly INoiseSuppressor? highQuality;
    private readonly StrengthMixer? standardMixer;
    private readonly StrengthMixer? highQualityMixer;
    private readonly float[] scratchPrevious = new float[VoicePipeline.FrameSamples];
    private readonly float[] scratchNext = new float[VoicePipeline.FrameSamples];
    private readonly float[] scratchSuppressed = new float[VoicePipeline.FrameSamples];
    private readonly CpuWatchdog? watchdog;
    private readonly Action? onHighQualityOverloaded;
    private int requestedMode;
    private int activeMode;
    private float strength = 0.7f;

    public NoiseModeSwitcher(
        INoiseSuppressor? standard,
        INoiseSuppressor? highQuality,
        NoiseCancellation initialMode = NoiseCancellation.Off,
        float initialStrength = 0.7f,
        CpuWatchdog? watchdog = null,
        Action? onHighQualityOverloaded = null)
    {
        this.standard = standard;
        this.highQuality = highQuality;
        this.watchdog = watchdog;
        this.onHighQualityOverloaded = onHighQualityOverloaded;
        standardMixer = standard is not null ? new StrengthMixer(standard.LatencySamples) : null;
        highQualityMixer = highQuality is not null ? new StrengthMixer(highQuality.LatencySamples) : null;
        var effective = NormalizeMode(initialMode);
        requestedMode = (int)effective;
        activeMode = (int)effective;
        strength = Math.Clamp(initialStrength, 0f, 1f);
    }

    public NoiseCancellation ActiveMode => (NoiseCancellation)Volatile.Read(ref activeMode);

    public float Strength
    {
        get => Volatile.Read(ref strength);
        set => Volatile.Write(ref strength, Math.Clamp(value, 0f, 1f));
    }

    /// <summary>Requests a mode change; applied cleanly at the boundary of the next 10 ms frame with a crossfade.</summary>
    public void RequestMode(NoiseCancellation mode)
    {
        var normalized = NormalizeMode(mode);
        if (normalized == NoiseCancellation.HighQuality && ActiveMode != NoiseCancellation.HighQuality)
        {
            watchdog?.Reset();
        }

        Volatile.Write(ref requestedMode, (int)normalized);
    }

    /// <summary>Processes one 480-sample frame on the voice thread with zero heap allocations.</summary>
    public void ProcessFrame(ReadOnlySpan<float> input, Span<float> output)
    {
        var prev = (NoiseCancellation)Volatile.Read(ref activeMode);
        var next = (NoiseCancellation)Volatile.Read(ref requestedMode);
        var mixStrength = Volatile.Read(ref strength);

        if (prev == next)
        {
            RunMode(prev, input, output, mixStrength);
            return;
        }

        // Crossfade over the 10 ms frame boundary so there is never a step/click.
        RunMode(prev, input, scratchPrevious, mixStrength);
        RunMode(next, input, scratchNext, mixStrength);

        var count = input.Length;
        for (var i = 0; i < count; i++)
        {
            var t = (float)(i + 1) / count;
            output[i] = scratchPrevious[i] * (1f - t) + scratchNext[i] * t;
        }

        Volatile.Write(ref activeMode, (int)next);
    }

    public void Dispose()
    {
        standard?.Dispose();
        highQuality?.Dispose();
    }

    private void RunMode(NoiseCancellation mode, ReadOnlySpan<float> input, Span<float> output, float mixStrength)
    {
        if (mode == NoiseCancellation.Standard && standard is not null && standardMixer is not null)
        {
            standard.Process(input, scratchSuppressed);
            standardMixer.Mix(input, scratchSuppressed, output, mixStrength);
            return;
        }

        if (mode == NoiseCancellation.HighQuality && highQuality is not null && highQualityMixer is not null)
        {
            var start = watchdog is not null ? Stopwatch.GetTimestamp() : 0L;
            highQuality.Process(input, scratchSuppressed);
            if (watchdog is not null)
            {
                var elapsed = Stopwatch.GetElapsedTime(start);
                if (watchdog.RecordFrame(elapsed, backlogFrames: 0))
                {
                    // Dispatch fallback off the voice thread so settings save never blocks audio.
                    if (onHighQualityOverloaded is { } handler)
                    {
                        ThreadPool.QueueUserWorkItem(_ => handler());
                    }
                }
            }

            highQualityMixer.Mix(input, scratchSuppressed, output, mixStrength);
            return;
        }

        input.CopyTo(output);
    }

    private NoiseCancellation NormalizeMode(NoiseCancellation mode) => mode switch
    {
        NoiseCancellation.Standard when standard is not null => NoiseCancellation.Standard,
        NoiseCancellation.HighQuality when highQuality is not null => NoiseCancellation.HighQuality,
        _ => NoiseCancellation.Off,
    };
}
