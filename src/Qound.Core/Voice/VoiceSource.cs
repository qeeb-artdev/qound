using NAudio.Wave;
using Qound.Core.Audio;

namespace Qound.Core.Voice;

/// <summary>
/// Stereo 48 kHz <see cref="ISampleProvider"/> fed into the Virtual Mic bus (never the Speaker). Reads mono voice
/// samples from <see cref="DriftBuffer"/> with zero allocations, applies Mic Voice volume (0..1), and drains silently
/// when <see cref="Enabled"/> is false.
/// </summary>
public sealed class VoiceSource : ISampleProvider
{
    private readonly DriftBuffer drift;
    private float[] monoScratch = new float[2048];
    private float volume = 1f;
    private volatile bool enabled = true;

    public VoiceSource(DriftBuffer drift) => this.drift = drift;

    public WaveFormat WaveFormat => AudioFormat.Engine;

    public bool Enabled
    {
        get => enabled;
        set => enabled = value;
    }

    /// <summary>Mic Voice volume from 0 to 1. Independent of Others clip volume (Q4).</summary>
    public float Volume
    {
        get => Volatile.Read(ref volume);
        set => Volatile.Write(ref volume, Math.Clamp(value, 0f, 1f));
    }

    public int Read(Span<float> buffer)
    {
        var frames = buffer.Length / AudioFormat.Channels;
        if (frames <= 0)
        {
            return 0;
        }

        if (monoScratch.Length < frames)
        {
            monoScratch = new float[frames];
        }

        var mono = monoScratch.AsSpan(0, frames);
        drift.Read(mono);

        if (!enabled)
        {
            buffer[..(frames * AudioFormat.Channels)].Clear();
            return frames * AudioFormat.Channels;
        }

        var gain = Volatile.Read(ref volume);
        for (var i = 0; i < frames; i++)
        {
            var s = mono[i] * gain;
            var offset = i * AudioFormat.Channels;
            buffer[offset] = s;
            buffer[offset + 1] = s;
        }

        return frames * AudioFormat.Channels;
    }
}
