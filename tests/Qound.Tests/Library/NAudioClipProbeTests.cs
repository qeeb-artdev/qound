using NAudio.Wave;
using Qound.Core.Library;

namespace Qound.Tests.Library;

/// <summary>Real decoding of WAV files written by the test. No audio device needed.</summary>
public sealed class NAudioClipProbeTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "qound-probe-" + Guid.NewGuid().ToString("N"));
    private readonly NAudioClipProbe probe = new();

    public NAudioClipProbeTests() => Directory.CreateDirectory(folder);

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private string WriteWav(string name, int sampleRate, int frames, Func<int, float> sample)
    {
        var path = Path.Combine(folder, name);
        using var writer = new WaveFileWriter(path, WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 1));
        var data = Enumerable.Range(0, frames).Select(sample).ToArray();
        writer.WriteSamples(data, 0, data.Length);
        return path;
    }

    [Fact]
    public void Probe_returns_duration_and_48_waveform_values()
    {
        // 2 seconds: silent first half, full scale second half.
        var path = WriteWav("half.wav", 48000, 96000, f => f < 48000 ? 0f : 1f);

        var result = probe.Probe(path, CancellationToken.None);

        Assert.Equal(2.0, result.Duration.TotalSeconds, 3);
        Assert.Equal(NAudioClipProbe.PeakCount, result.Waveform.Peaks.Length);
        Assert.All(result.Waveform.Peaks.Take(23), p => Assert.Equal(0, p));
        Assert.All(result.Waveform.Peaks.Skip(25), p => Assert.Equal(255, p));
    }

    [Fact]
    public void A_very_short_clip_still_gets_48_values()
    {
        var path = WriteWav("blip.wav", 48000, 100, _ => 0.5f);

        var result = probe.Probe(path, CancellationToken.None);

        Assert.Equal(48, result.Waveform.Peaks.Length);
        Assert.All(result.Waveform.Peaks, p => Assert.Equal(128, p));
    }

    [Fact]
    public void Duration_is_right_for_another_sample_rate()
    {
        var path = WriteWav("44k.wav", 44100, 44100 * 3, _ => 0.1f);

        var result = probe.Probe(path, CancellationToken.None);

        Assert.Equal(3.0, result.Duration.TotalSeconds, 2);
    }

    [Fact]
    public void Probe_of_garbage_throws()
    {
        var path = Path.Combine(folder, "garbage.wav");
        File.WriteAllBytes(path, Enumerable.Range(0, 500).Select(i => (byte)i).ToArray());

        Assert.ThrowsAny<Exception>(() => probe.Probe(path, CancellationToken.None));
    }

    [Fact]
    public void Probe_of_an_empty_wav_throws()
    {
        var path = WriteWav("empty.wav", 48000, 0, _ => 0f);

        Assert.ThrowsAny<Exception>(() => probe.Probe(path, CancellationToken.None));
    }
}
