using NAudio.Wave;
using Qound.Core.Audio;
using Qound.Core.Settings;

namespace Qound.Core.Voice;

public enum NoiseTestPhase
{
    Idle,
    Recording,
    Playing,
}

/// <summary>
/// The 5-second noise cancellation test (CLAUDE rule 8, Q32): taps the live <see cref="VoicePipeline"/> into a single
/// preallocated in-memory <c>float[]</c>, processes it offline with the chosen noise level and strength, plays it back
/// once to the Speaker only (never to the Virtual Mic), and zeroes the buffers on completion or cancel. Never touches
/// the file system.
/// </summary>
public sealed class NoiseTest : IDisposable
{
    public const int DurationSeconds = 5;
    public const int TotalSamples = AudioFormat.EngineRate * DurationSeconds; // 240,000 mono samples

    private readonly VoicePipeline pipeline;
    private readonly Func<Func<IClipStream>, PlayOutcome> playSpeakerOnly;
    private readonly Func<NoiseCancellation, INoiseSuppressor?> createOfflineSuppressor;
    private readonly float[] recorded = new float[TotalSamples];
    private readonly float[] processed = new float[TotalSamples];
    private readonly object gate = new();

    private NoiseTestPhase phase = NoiseTestPhase.Idle;
    private NoiseCancellation activeLevel;
    private float activeStrength;
    private int samplesRecorded;
    private ClipPlayback? activePlayback;
    private bool disposed;

    public NoiseTest(
        VoicePipeline pipeline,
        Func<Func<IClipStream>, PlayOutcome> playSpeakerOnly,
        Func<NoiseCancellation, INoiseSuppressor?>? createOfflineSuppressor = null)
    {
        this.pipeline = pipeline;
        this.playSpeakerOnly = playSpeakerOnly;
        this.createOfflineSuppressor = createOfflineSuppressor ?? (_ => null);
    }

    public event EventHandler? PhaseChanged;

    public NoiseTestPhase Phase
    {
        get
        {
            lock (gate)
            {
                return phase;
            }
        }
    }

    /// <summary>Remaining seconds (0..5) during recording.</summary>
    public double RecordedSeconds
    {
        get
        {
            lock (gate)
            {
                return (double)samplesRecorded / AudioFormat.EngineRate;
            }
        }
    }

    /// <summary>True when all in-memory audio buffers are completely zeroed (CLAUDE rule 8).</summary>
    public bool AreBuffersClear
    {
        get
        {
            lock (gate)
            {
                for (var i = 0; i < recorded.Length; i++)
                {
                    if (recorded[i] != 0f || processed[i] != 0f)
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }

    /// <summary>Starts recording 5 seconds of mic audio in memory, then plays it back on the Speaker only.</summary>
    public bool Start(NoiseCancellation level, int strengthPercent)
    {
        lock (gate)
        {
            if (disposed || phase != NoiseTestPhase.Idle)
            {
                return false;
            }

            Array.Clear(recorded);
            Array.Clear(processed);
            activeLevel = level;
            activeStrength = Math.Clamp(strengthPercent, 0, 100) / 100f;
            samplesRecorded = 0;
            phase = NoiseTestPhase.Recording;
        }

        pipeline.RawTap = OnTapFrame;
        PhaseChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Cancels recording or playback and clears all in-memory audio buffers immediately.</summary>
    public void Cancel()
    {
        ClipPlayback? playbackToStop;
        var changed = false;

        lock (gate)
        {
            playbackToStop = activePlayback;
            activePlayback = null;
            if (phase != NoiseTestPhase.Idle)
            {
                phase = NoiseTestPhase.Idle;
                changed = true;
            }

            samplesRecorded = 0;
            Array.Clear(recorded);
            Array.Clear(processed);
        }

        pipeline.RawTap = null;
        if (playbackToStop is not null)
        {
            playbackToStop.Finished -= OnPlaybackFinished;
            playbackToStop.Stop();
        }

        if (changed)
        {
            PhaseChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Dispose()
    {
        disposed = true;
        Cancel();
    }

    private void OnTapFrame(ReadOnlySpan<float> frame)
    {
        var completed = false;
        lock (gate)
        {
            if (phase != NoiseTestPhase.Recording)
            {
                return;
            }

            var remaining = TotalSamples - samplesRecorded;
            var toCopy = Math.Min(remaining, frame.Length);
            frame[..toCopy].CopyTo(recorded.AsSpan(samplesRecorded, toCopy));
            samplesRecorded += toCopy;
            if (samplesRecorded >= TotalSamples)
            {
                completed = true;
                phase = NoiseTestPhase.Playing;
            }
        }

        if (completed)
        {
            pipeline.RawTap = null;
            ProcessAndPlay();
        }
    }

    private void ProcessAndPlay()
    {
        NoiseCancellation level;
        float strength;
        lock (gate)
        {
            if (phase != NoiseTestPhase.Playing || disposed)
            {
                return;
            }

            level = activeLevel;
            strength = activeStrength;
        }

        RunOfflineProcessing(level, strength);
        PhaseChanged?.Invoke(this, EventArgs.Empty);

        var outcome = playSpeakerOnly(() => new MemoryMonoClipStream(processed));
        if (!outcome.Started || outcome.Playback is null)
        {
            FinishAndClear();
            return;
        }

        var playback = outcome.Playback;
        lock (gate)
        {
            if (phase != NoiseTestPhase.Playing || disposed)
            {
                playback.Stop();
                Array.Clear(recorded);
                Array.Clear(processed);
                return;
            }

            activePlayback = playback;
        }

        playback.Finished += OnPlaybackFinished;
        if (playback.IsFinished)
        {
            OnPlaybackFinished(playback, EventArgs.Empty);
        }
    }

    private void RunOfflineProcessing(NoiseCancellation level, float strength)
    {
        if (level == NoiseCancellation.Off)
        {
            recorded.CopyTo(processed, 0);
            return;
        }

        using var suppressor = createOfflineSuppressor(level);
        if (suppressor is null)
        {
            recorded.CopyTo(processed, 0);
            return;
        }

        var frameSize = suppressor.FrameSize;
        var mixer = new StrengthMixer(suppressor.LatencySamples);
        var tempOut = new float[frameSize];

        for (var offset = 0; offset + frameSize <= TotalSamples; offset += frameSize)
        {
            var src = recorded.AsSpan(offset, frameSize);
            var dst = processed.AsSpan(offset, frameSize);
            suppressor.Process(src, tempOut);
            mixer.Mix(src, tempOut, dst, strength);
        }
    }

    private void OnPlaybackFinished(object? sender, EventArgs e)
    {
        if (sender is ClipPlayback playback)
        {
            playback.Finished -= OnPlaybackFinished;
        }

        FinishAndClear();
    }

    private void FinishAndClear()
    {
        lock (gate)
        {
            activePlayback = null;
            phase = NoiseTestPhase.Idle;
            samplesRecorded = 0;
            Array.Clear(recorded);
            Array.Clear(processed);
        }

        PhaseChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class MemoryMonoClipStream(float[] monoSamples) : IClipStream
    {
        private int position;

        public WaveFormat WaveFormat => AudioFormat.Engine;

        public TimeSpan? Duration => TimeSpan.FromSeconds(DurationSeconds);

        public int Read(Span<float> buffer)
        {
            var remaining = monoSamples.Length - position;
            if (remaining <= 0)
            {
                return 0;
            }

            var frames = Math.Min(remaining, buffer.Length / AudioFormat.Channels);
            for (var i = 0; i < frames; i++)
            {
                var sample = monoSamples[position + i];
                buffer[i * 2] = sample;
                buffer[i * 2 + 1] = sample;
            }

            position += frames;
            return frames * AudioFormat.Channels;
        }

        public void Dispose()
        {
        }
    }
}
