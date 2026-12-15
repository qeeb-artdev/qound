namespace Qound.Core.Audio;

/// <summary>A clip that is playing. Stop it, or wait for <see cref="Finished"/>.</summary>
public sealed class ClipPlayback
{
    private readonly List<ClipSource> sources = new();
    private readonly int outputCount;
    private int remaining;
    private float volume;

    internal ClipPlayback(string name, float volume, int outputCount)
    {
        Name = name;
        this.volume = volume;
        this.outputCount = outputCount;
        remaining = outputCount;
    }

    /// <summary>The clip name given when it was played.</summary>
    public string Name { get; }

    /// <summary>True once the clip has ended on every output.</summary>
    public bool IsFinished => Volatile.Read(ref remaining) == 0;

    /// <summary>
    /// Raised once, when the clip has ended on every output (it ran to the end, or <see cref="Stop"/> was called).
    /// It is raised on the audio thread, so a handler must be quick and must hand work to the UI thread itself.
    /// </summary>
    public event EventHandler? Finished;

    /// <summary>The clip volume from 0 to 1.5 (0 to 150%). Applies at once, even mid-clip.</summary>
    public float Volume
    {
        get => volume;
        set
        {
            volume = Math.Clamp(value, 0f, ClipRequest.MaxVolume);
            lock (sources)
            {
                foreach (var source in sources)
                {
                    source.Volume = volume;
                }
            }
        }
    }

    /// <summary>Stops the clip on every output. It ends within one audio buffer.</summary>
    public void Stop()
    {
        lock (sources)
        {
            foreach (var source in sources)
            {
                source.Stop();
            }
        }
    }

    /// <summary>Makes the source that plays this clip on one output. Call once per output, before adding it to a bus.</summary>
    internal ClipSource CreateSource(IClipStream stream)
    {
        if (sources.Count >= outputCount)
        {
            throw new InvalidOperationException("Every output already has a source.");
        }

        var source = new ClipSource(stream, volume, OnSourceEnded);
        lock (sources)
        {
            sources.Add(source);
        }

        return source;
    }

    private void OnSourceEnded()
    {
        if (Interlocked.Decrement(ref remaining) == 0)
        {
            Finished?.Invoke(this, EventArgs.Empty);
        }
    }
}
