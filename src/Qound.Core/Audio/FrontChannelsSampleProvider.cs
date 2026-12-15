using NAudio.Wave;

namespace Qound.Core.Audio;

/// <summary>Turns a surround source (more than two channels) into stereo by keeping the first two channels of each frame.</summary>
internal sealed class FrontChannelsSampleProvider : ISampleProvider
{
    private readonly ISampleProvider source;
    private readonly int channels;
    private float[] scratch = Array.Empty<float>();

    public FrontChannelsSampleProvider(ISampleProvider source)
    {
        this.source = source;
        channels = source.WaveFormat.Channels;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, 2);
    }

    public WaveFormat WaveFormat { get; }

    public int Read(Span<float> buffer)
    {
        var frames = buffer.Length / 2;
        var wanted = frames * channels;
        if (scratch.Length < wanted)
        {
            scratch = new float[wanted];
        }

        var read = source.Read(scratch.AsSpan(0, wanted));
        var framesRead = read / channels;
        for (var i = 0; i < framesRead; i++)
        {
            buffer[i * 2] = scratch[i * channels];
            buffer[i * 2 + 1] = scratch[i * channels + 1];
        }

        return framesRead * 2;
    }
}
