using NAudio.Vorbis;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Qound.Core.Audio;

/// <summary>
/// Opens MP3, WAV, OGG and FLAC with NAudio and converts them to 32-bit float stereo at the output's sample rate.
/// WAV and MP3 use AudioFileReader, OGG uses NAudio.Vorbis, and FLAC uses Media Foundation (Windows).
/// </summary>
public sealed class NAudioClipLoader : IClipLoader
{
    public IClipStream Open(string path, int sampleRate)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("The clip file does not exist.", path);
        }

        var reader = CreateReader(path);
        try
        {
            return new ConvertedClip(reader, sampleRate);
        }
        catch
        {
            reader.Dispose();
            throw;
        }
    }

    private static WaveStream CreateReader(string path)
    {
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".ogg":
                return new VorbisWaveReader(path);
            case ".flac" when OperatingSystem.IsWindows():
                return new MediaFoundationReader(path);
            case ".wav":
            case ".mp3":
                return new AudioFileReader(path);
            default:
                throw new NotSupportedException("Not a supported sound file.");
        }
    }

    /// <summary>The file reader plus the steps that turn it into float, stereo, at the wanted rate.</summary>
    private sealed class ConvertedClip : IClipStream
    {
        private readonly WaveStream reader;
        private readonly ISampleProvider converted;

        public ConvertedClip(WaveStream reader, int sampleRate)
        {
            this.reader = reader;
            ISampleProvider samples = reader.ToSampleProvider();
            samples = ToStereo(samples);
            if (samples.WaveFormat.SampleRate != sampleRate)
            {
                samples = new WdlResamplingSampleProvider(samples, sampleRate);
            }

            converted = samples;
        }

        public WaveFormat WaveFormat => converted.WaveFormat;

        public TimeSpan? Duration => reader.TotalTime > TimeSpan.Zero ? reader.TotalTime : null;

        public int Read(Span<float> buffer) => converted.Read(buffer);

        public void Dispose() => reader.Dispose();

        private static ISampleProvider ToStereo(ISampleProvider source) => source.WaveFormat.Channels switch
        {
            1 => new MonoToStereoSampleProvider(source),
            2 => source,
            // Surround files: keep the front left and right channels.
            _ => new FrontChannelsSampleProvider(source),
        };
    }
}
