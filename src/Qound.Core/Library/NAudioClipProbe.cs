using Qound.Core.Audio;

namespace Qound.Core.Library;

/// <summary>Decodes the whole file with <see cref="IClipLoader"/> and folds its peaks into 48 values (0 to 255).</summary>
public sealed class NAudioClipProbe : IClipProbe
{
    /// <summary>How many peak values a tile draws (DESIGN, clip tile).</summary>
    public const int PeakCount = 48;

    /// <summary>The rate files are decoded at while probing; the engine's own rate.</summary>
    public const int ProbeRate = 48000;

    // 10 ms windows: fine enough for 48 bars even on a half-second clip.
    private const int WindowFrames = ProbeRate / 100;

    private readonly IClipLoader loader;

    public NAudioClipProbe(IClipLoader? loader = null) => this.loader = loader ?? new NAudioClipLoader();

    public ProbeResult Probe(string path, CancellationToken cancellationToken)
    {
        using var stream = loader.Open(path, ProbeRate);
        var channels = stream.WaveFormat.Channels;
        var rate = stream.WaveFormat.SampleRate;
        var buffer = new float[WindowFrames * channels * 8];
        var windows = new List<float>();
        var windowPeak = 0f;
        var inWindow = 0;
        long frames = 0;
        int read;
        while ((read = stream.Read(buffer.AsSpan())) > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var i = 0; i < read; i++)
            {
                windowPeak = Math.Max(windowPeak, Math.Abs(buffer[i]));
                if ((i + 1) % channels != 0)
                {
                    continue;
                }

                frames++;
                if (++inWindow == WindowFrames)
                {
                    windows.Add(windowPeak);
                    windowPeak = 0;
                    inWindow = 0;
                }
            }
        }

        if (inWindow > 0)
        {
            windows.Add(windowPeak);
        }

        if (frames == 0)
        {
            throw new InvalidDataException("The file holds no audio.");
        }

        return new ProbeResult(TimeSpan.FromSeconds((double)frames / rate), Fold(windows));
    }

    private static Waveform Fold(List<float> windows)
    {
        var peaks = new byte[PeakCount];
        for (var b = 0; b < PeakCount; b++)
        {
            var start = b * windows.Count / PeakCount;
            var end = Math.Max(start + 1, (b + 1) * windows.Count / PeakCount);
            var peak = 0f;
            for (var w = start; w < end && w < windows.Count; w++)
            {
                peak = Math.Max(peak, windows[w]);
            }

            peaks[b] = (byte)Math.Round(Math.Clamp(peak, 0f, 1f) * 255);
        }

        return Waveform.From(peaks);
    }
}
