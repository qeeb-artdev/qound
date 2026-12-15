using NAudio.Wave;

namespace Qound.Core.Audio;

/// <summary>
/// Wraps one clip stream on one bus: applies the clip volume, can be stopped from any thread, and tells its owner
/// once when it has ended (the clip ran out, or it was stopped). Closes the stream when it ends.
/// </summary>
internal sealed class ClipSource : ISampleProvider
{
    private readonly IClipStream stream;
    private readonly Action onEnded;
    private volatile bool stopped;
    private int ended;
    private float volume;
    private readonly int channels;
    private long framesRead;

    public ClipSource(IClipStream stream, float volume, Action onEnded)
    {
        this.stream = stream;
        channels = stream.WaveFormat.Channels;
        this.volume = volume;
        this.onEnded = onEnded;
    }

    public WaveFormat WaveFormat => stream.WaveFormat;

    public float Volume
    {
        get => volume;
        set => volume = value;
    }

    public void Stop() => stopped = true;

    /// <summary>Frames played so far. Written only by the audio thread, read by any thread.</summary>
    public long FramesRead => Volatile.Read(ref framesRead);

    public int Read(Span<float> buffer)
    {
        if (Volatile.Read(ref ended) != 0)
        {
            return 0;
        }

        // The mixer drops an input after any short read, so keep reading until the buffer is full or the clip ends.
        var read = 0;
        while (!stopped && read < buffer.Length)
        {
            var got = stream.Read(buffer[read..]);
            if (got <= 0)
            {
                break;
            }

            read += got;
        }

        if (read == 0)
        {
            End();
            return 0;
        }

        Volatile.Write(ref framesRead, framesRead + read / channels);
        var gain = volume;
        if (gain != 1f)
        {
            for (var i = 0; i < read; i++)
            {
                buffer[i] *= gain;
            }
        }

        return read;
    }

    /// <summary>
    /// Ends this source: closes the stream and tells the owner. Safe to call more than once; only the first call counts.
    /// Called when a read returns nothing, and by the bus when the mixer removes this input.
    /// </summary>
    public void End()
    {
        if (Interlocked.Exchange(ref ended, 1) != 0)
        {
            return;
        }

        stream.Dispose();
        onEnded();
    }
}
