namespace Qound.Core.Voice;

/// <summary>
/// A real-time 48 kHz mono noise suppressor operating on fixed-size 10 ms (480-sample) frames.
/// Implementations must allocate nothing in <see cref="Process"/>.
/// </summary>
public interface INoiseSuppressor : IDisposable
{
    int FrameSize { get; }

    /// <summary>Algorithmic latency in 48 kHz samples (used to align the dry copy in <see cref="StrengthMixer"/>).</summary>
    int LatencySamples { get; }

    TimeSpan Latency { get; }

    void Process(ReadOnlySpan<float> input, Span<float> output);
}
