using NAudio.Wave;
using Qound.Core.Audio;

namespace Qound.Tests.Audio;

/// <summary>Real decoding of WAV files written by the test. No audio device needed.</summary>
public sealed class NAudioClipLoaderTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "qound-tests-" + Guid.NewGuid().ToString("N"));
    private readonly NAudioClipLoader loader = new();

    public NAudioClipLoaderTests() => Directory.CreateDirectory(folder);

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private string WriteWav(string name, int sampleRate, int channels, int frames, Func<int, int, float> sample)
    {
        var path = Path.Combine(folder, name);
        using var writer = new WaveFileWriter(path, WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels));
        var data = new float[frames * channels];
        for (var f = 0; f < frames; f++)
        {
            for (var c = 0; c < channels; c++)
            {
                data[f * channels + c] = sample(f, c);
            }
        }

        writer.WriteSamples(data, 0, data.Length);
        return path;
    }

    private static float[] ReadAll(IClipStream stream)
    {
        var all = new List<float>();
        var buffer = new float[4096];
        int read;
        while ((read = stream.Read(buffer.AsSpan())) > 0)
        {
            all.AddRange(buffer.AsSpan(0, read).ToArray());
        }

        return all.ToArray();
    }

    [Fact]
    public void Stereo_wav_at_the_output_rate_comes_through_unchanged()
    {
        var path = WriteWav("stereo.wav", 48000, 2, 480, (_, c) => c == 0 ? 0.25f : -0.5f);

        using var clip = loader.Open(path, 48000);
        var samples = ReadAll(clip);

        Assert.Equal(WaveFormatEncoding.IeeeFloat, clip.WaveFormat.Encoding);
        Assert.Equal(2, clip.WaveFormat.Channels);
        Assert.Equal(48000, clip.WaveFormat.SampleRate);
        Assert.Equal(480 * 2, samples.Length);
        Assert.Equal(0.25f, samples[0], 1e-6f);
        Assert.Equal(-0.5f, samples[1], 1e-6f);
    }

    [Fact]
    public void Mono_wav_is_converted_to_stereo_at_the_output_rate()
    {
        var path = WriteWav("mono.wav", 44100, 1, 4410, (_, _) => 0.5f); // 0.1 s

        using var clip = loader.Open(path, 48000);
        var samples = ReadAll(clip);

        Assert.Equal(2, clip.WaveFormat.Channels);
        Assert.Equal(48000, clip.WaveFormat.SampleRate);
        var frames = samples.Length / 2;
        Assert.InRange(frames, 4700, 4900); // about 0.1 s at 48 kHz
        // Away from the edges the resampled level is the same on both channels.
        Assert.Equal(samples[2000], samples[2001], 1e-6f);
        Assert.Equal(0.5f, samples[2000], 0.01f);
    }

    [Fact]
    public void Surround_wav_keeps_the_front_left_and_right_channels()
    {
        var path = WriteWav("surround.wav", 48000, 6, 100, (_, c) => (c + 1) / 10f);

        using var clip = loader.Open(path, 48000);
        var samples = ReadAll(clip);

        Assert.Equal(2, clip.WaveFormat.Channels);
        Assert.Equal(200, samples.Length);
        Assert.Equal(0.1f, samples[0], 1e-6f);
        Assert.Equal(0.2f, samples[1], 1e-6f);
    }

    [Fact]
    public void Missing_file_throws_file_not_found()
    {
        Assert.Throws<FileNotFoundException>(() => loader.Open(Path.Combine(folder, "gone.wav"), 48000));
    }

    [Fact]
    public void Damaged_file_throws_something_other_than_file_not_found()
    {
        var path = Path.Combine(folder, "bad.wav");
        File.WriteAllText(path, "this is not a sound");

        var error = Record.Exception(() => loader.Open(path, 48000));

        Assert.NotNull(error);
        Assert.IsNotType<FileNotFoundException>(error);
    }

    [Fact]
    public void Unsupported_file_type_is_refused()
    {
        var path = Path.Combine(folder, "notes.txt");
        File.WriteAllText(path, "hello");

        Assert.Throws<NotSupportedException>(() => loader.Open(path, 48000));
    }
}
