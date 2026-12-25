using NAudio.Wave;
using Qound.Core.Audio;

namespace Qound.Tests.Audio;

/// <summary>An output device that does nothing on its own: the test pulls samples from it.</summary>
internal sealed class FakeRenderer : IAudioRenderer
{
    public FakeRenderer(int sampleRate) => SampleRate = sampleRate;

    public event EventHandler? Invalidated;

    public int SampleRate { get; }

    public void TriggerInvalidated() => Invalidated?.Invoke(this, EventArgs.Empty);

    public ISampleProvider? Source { get; private set; }

    public int StartCount { get; private set; }

    public bool Disposed { get; private set; }

    public void Start(ISampleProvider source)
    {
        Source = source;
        StartCount++;
    }

    /// <summary>Reads <paramref name="frames"/> stereo frames, as the audio thread would.</summary>
    public float[] Pull(int frames)
    {
        var buffer = new float[frames * 2];
        var read = Source!.Read(buffer.AsSpan());
        Assert.Equal(buffer.Length, read); // the mixer keeps the device fed, even with silence
        return buffer;
    }

    /// <summary>Reads into a buffer the test owns, so nothing is allocated by the pull itself.</summary>
    public int PullInto(float[] buffer) => Source!.Read(buffer.AsSpan());

    public void Dispose() => Disposed = true;
}

internal sealed class FakeOutputs : IOutputFactory
{
    public FakeOutputs(int speakerRate = 48000, int? virtualMicRate = 48000)
    {
        Speaker = new FakeRenderer(speakerRate);
        VirtualMic = virtualMicRate is int rate ? new FakeRenderer(rate) : null;
    }

    public FakeRenderer Speaker { get; }

    public FakeRenderer? VirtualMic { get; }

    public int SpeakerOpens { get; private set; }

    public int VirtualMicOpens { get; private set; }

    public IAudioRenderer OpenSpeaker()
    {
        SpeakerOpens++;
        return Speaker;
    }

    public IAudioRenderer? OpenVirtualMic()
    {
        VirtualMicOpens++;
        return VirtualMic;
    }
}

/// <summary>A clip of <c>frames</c> stereo frames where every sample is <c>level</c>.</summary>
internal sealed class FakeClipStream : IClipStream
{
    private readonly int maxFramesPerRead;
    private int framesLeft;

    public FakeClipStream(int sampleRate, int frames, float level, int channels = 2, int maxFramesPerRead = int.MaxValue)
    {
        this.maxFramesPerRead = maxFramesPerRead;
        framesLeft = frames;
        Level = level;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
    }

    public float Level { get; }

    public TimeSpan? Duration { get; init; }

    public bool Disposed { get; private set; }

    public WaveFormat WaveFormat { get; }

    public int Read(Span<float> buffer)
    {
        var channels = WaveFormat.Channels;
        var frames = Math.Min(Math.Min(buffer.Length / channels, framesLeft), maxFramesPerRead);
        buffer[..(frames * channels)].Fill(Level);
        framesLeft -= frames;
        return frames * channels;
    }

    public void Dispose() => Disposed = true;
}

/// <summary>Hands out fake clips by path, or throws like a real loader would.</summary>
internal sealed class FakeLoader : IClipLoader
{
    private readonly Dictionary<string, Func<int, IClipStream>> clips = new();

    public List<(string Path, int SampleRate)> Opens { get; } = new();

    public List<FakeClipStream> Streams { get; } = new();

    public void AddClip(string path, int frames, float level) =>
        clips[path] = rate => Track(new FakeClipStream(rate, frames, level)
        {
            Duration = TimeSpan.FromSeconds((double)frames / rate),
        });

    /// <summary>A clip whose decoder can't tell its length.</summary>
    public void AddClipWithoutDuration(string path, int frames, float level) =>
        clips[path] = rate => Track(new FakeClipStream(rate, frames, level));

    /// <summary>Opens fine for the first output and fails for the second.</summary>
    public void AddFailsOnSecondOpen(string path, int frames, float level)
    {
        var opens = 0;
        clips[path] = rate => ++opens % 2 == 0
            ? throw new InvalidDataException("not a sound")
            : Track(new FakeClipStream(rate, frames, level));
    }

    public void AddMissing(string path) =>
        clips[path] = _ => throw new FileNotFoundException("missing", path);

    public void AddDamaged(string path) =>
        clips[path] = _ => throw new InvalidDataException("not a sound");

    public void AddChunky(string path, int frames, float level, int maxFramesPerRead) =>
        clips[path] = rate => Track(new FakeClipStream(rate, frames, level, maxFramesPerRead: maxFramesPerRead));

    public void AddMono(string path, int frames, float level) =>
        clips[path] = rate => Track(new FakeClipStream(rate, frames, level, channels: 1));

    public IClipStream Open(string path, int sampleRate)
    {
        Opens.Add((path, sampleRate));
        return clips[path](sampleRate);
    }

    private FakeClipStream Track(FakeClipStream stream)
    {
        Streams.Add(stream);
        return stream;
    }
}
