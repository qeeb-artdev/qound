namespace Qound.Core.Library;

/// <summary>Reads a sound file once to learn its length and the peaks drawn on its tile.</summary>
public interface IClipProbe
{
    /// <summary>Throws if the file cannot be opened or decoded, or holds no audio.</summary>
    ProbeResult Probe(string path, CancellationToken cancellationToken);
}

/// <param name="Duration">How long the clip plays.</param>
/// <param name="Waveform">The tile waveform.</param>
public sealed record ProbeResult(TimeSpan Duration, Waveform Waveform);
