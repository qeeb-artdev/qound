using NAudio.Wave;

namespace Qound.Core.Audio;

/// <summary>
/// A 2-second test chime generated in code (two soft sine notes with smooth fade in/out, Q33). No audio file ships
/// with Qound. Stereo 32-bit float at <see cref="AudioFormat.EngineRate"/>.
/// </summary>
public sealed class TestChime : IClipStream
{
    public static readonly TimeSpan Length = TimeSpan.FromSeconds(2);
    private const double FirstFreqHz = 523.25;  // C5
    private const double SecondFreqHz = 659.25; // E5
    private const float PeakGain = 0.25f;

    private readonly int totalFrames;
    private readonly int switchFrame;
    private readonly int fadeFrames;
    private int frameIndex;

    public TestChime(int sampleRate = AudioFormat.EngineRate)
    {
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, AudioFormat.Channels);
        totalFrames = (int)(sampleRate * Length.TotalSeconds);
        switchFrame = totalFrames / 2;
        fadeFrames = Math.Max(1, sampleRate / 20); // 50 ms smooth envelope
    }

    public WaveFormat WaveFormat { get; }

    public TimeSpan? Duration => Length;

    public int Read(Span<float> buffer)
    {
        var remaining = totalFrames - frameIndex;
        if (remaining <= 0)
        {
            return 0;
        }

        var framesToWrite = Math.Min(remaining, buffer.Length / AudioFormat.Channels);
        var rate = (double)WaveFormat.SampleRate;
        for (var i = 0; i < framesToWrite; i++)
        {
            var f = frameIndex + i;
            var isSecond = f >= switchFrame;
            var localFrame = isSecond ? f - switchFrame : f;
            var noteLength = isSecond ? totalFrames - switchFrame : switchFrame;
            var freq = isSecond ? SecondFreqHz : FirstFreqHz;

            var env = 1.0;
            if (localFrame < fadeFrames)
            {
                env = (double)localFrame / fadeFrames;
            }
            else if (localFrame > noteLength - fadeFrames)
            {
                env = Math.Max(0.0, (double)(noteLength - localFrame) / fadeFrames);
            }

            var sample = (float)(Math.Sin(2.0 * Math.PI * freq * localFrame / rate) * env * PeakGain);
            var offset = i * AudioFormat.Channels;
            buffer[offset] = sample;
            buffer[offset + 1] = sample;
        }

        frameIndex += framesToWrite;
        return framesToWrite * AudioFormat.Channels;
    }

    public void Dispose()
    {
    }
}
