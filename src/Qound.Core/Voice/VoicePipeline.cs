using Qound.Core.Audio;
using Qound.Core.Meters;

namespace Qound.Core.Voice;

/// <summary>
/// Real-time mic voice pipeline: downmixes capture packets to mono, resamples any capture rate (44.1 kHz, 16 kHz,
/// 48 kHz) to 48 kHz, re-chunks into exact 10 ms (480-sample) frames, passes through an optional noise-suppressor
/// slot (pass-through until Piece 8), records the Mic meter peak, and writes into <see cref="DriftBuffer"/>.
/// All working buffers are preallocated so the running path allocates nothing.
/// </summary>
public sealed class VoicePipeline : IDisposable
{
    public const int FrameSamples = AudioFormat.EngineRate / 100; // 480 samples = 10 ms at 48 kHz
    private const int CaptureRingMask = 32767; // 32,768 mono samples
    private const int CaptureRingSize = CaptureRingMask + 1;

    private readonly DriftBuffer drift = new(targetFillMs: 10);
    private readonly PeakMeter micPeak = new();
    private readonly float[] captureRing = new float[CaptureRingSize];
    private readonly float[] processChunk = new float[2048];
    private readonly float[] frameIn = new float[FrameSamples];
    private readonly float[] frameOut = new float[FrameSamples];
    private readonly AutoResetEvent dataReady = new(false);
    private readonly object lifecycleGate = new();

    private IAudioCapture? capture;
    private Thread? workerThread;
    private int captureRate = AudioFormat.EngineRate;
    private int captureChannels = 1;
    private long captureWrite;
    private long captureRead;
    private int frameFill;
    private double resamplePhase;
    private float prevInputSample;
    private bool hasPrevSample;
    private Action<ReadOnlySpan<float>, Span<float>>? suppressor;
    private Action<ReadOnlySpan<float>>? rawTap;
    private volatile bool running;
    private volatile bool disposed;

    public VoicePipeline() => Source = new VoiceSource(drift);

    public DriftBuffer Drift => drift;

    public VoiceSource Source { get; }

    public bool IsRunning => running;

    /// <summary>Optional noise suppressor delegate invoked on each 480-sample 48 kHz frame (Pieces 8 &amp; 9).</summary>
    public Action<ReadOnlySpan<float>, Span<float>>? Suppressor
    {
        get => Volatile.Read(ref suppressor);
        set => Volatile.Write(ref suppressor, value);
    }

    /// <summary>Optional in-memory 48 kHz mono tap for the 5-second noise test (Piece 9). Never writes to disk.</summary>
    public Action<ReadOnlySpan<float>>? RawTap
    {
        get => Volatile.Read(ref rawTap);
        set => Volatile.Write(ref rawTap, value);
    }

    /// <summary>Starts capturing from <paramref name="audioCapture"/> on a dedicated above-normal voice thread.</summary>
    public void Start(IAudioCapture audioCapture, bool useWorkerThread = true)
    {
        lock (lifecycleGate)
        {
            StopLocked();
            if (disposed)
            {
                return;
            }

            capture = audioCapture;
            captureRate = Math.Max(8000, audioCapture.SampleRate);
            captureChannels = Math.Max(1, audioCapture.Channels);
            captureWrite = 0;
            captureRead = 0;
            frameFill = 0;
            resamplePhase = 0d;
            prevInputSample = 0f;
            hasPrevSample = false;
            drift.Clear();
            running = true;

            if (useWorkerThread)
            {
                workerThread = new Thread(WorkerLoop)
                {
                    Name = "Qound.VoicePipeline",
                    IsBackground = true,
                    Priority = ThreadPriority.AboveNormal,
                };
                workerThread.Start();
            }

            audioCapture.Start(OnCaptureSamples);
        }
    }

    /// <summary>Stops capture and voice processing cleanly.</summary>
    public void Stop()
    {
        lock (lifecycleGate)
        {
            StopLocked();
        }
    }

    /// <summary>Takes the largest mic peak since the last call for the Mixer's Mic meter.</summary>
    public float TakeMicPeak() => micPeak.Take();

    /// <summary>
    /// Drains all queued capture samples through resampling, 10 ms framing, suppression, metering, and into
    /// <see cref="Drift"/>. Called by the worker thread in live mode and directly by deterministic unit tests.
    /// </summary>
    public void ProcessAvailable()
    {
        while (true)
        {
            var r = Volatile.Read(ref captureRead);
            var w = Volatile.Read(ref captureWrite);
            var count = (int)Math.Min(w - r, processChunk.Length);
            if (count <= 0)
            {
                break;
            }

            for (var i = 0; i < count; i++)
            {
                processChunk[i] = captureRing[(int)((r + i) & CaptureRingMask)];
            }

            Volatile.Write(ref captureRead, r + count);
            ProcessMonoInput(processChunk.AsSpan(0, count));
        }
    }

    public void Dispose()
    {
        lock (lifecycleGate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            StopLocked();
        }

        dataReady.Dispose();
    }

    private void StopLocked()
    {
        running = false;
        if (capture is not null)
        {
            try
            {
                capture.Stop();
            }
            catch
            {
                // Ignore device teardown errors.
            }

            capture.Dispose();
            capture = null;
        }

        dataReady.Set();
        if (workerThread is not null)
        {
            workerThread.Join(TimeSpan.FromSeconds(1));
            workerThread = null;
        }

        drift.Clear();
    }

    private void OnCaptureSamples(ReadOnlySpan<float> interleaved, long qpcTimestamp)
    {
        if (!running)
        {
            return;
        }

        var channels = captureChannels;
        var frames = interleaved.Length / channels;
        if (frames <= 0)
        {
            return;
        }

        var w = Volatile.Read(ref captureWrite);
        var r = Volatile.Read(ref captureRead);
        var free = CaptureRingSize - (int)(w - r);
        if (frames > free)
        {
            r += frames - free;
            Volatile.Write(ref captureRead, r);
        }

        if (channels == 1)
        {
            for (var i = 0; i < frames; i++)
            {
                captureRing[(int)(w & CaptureRingMask)] = interleaved[i];
                w++;
            }
        }
        else
        {
            var inv = 1f / channels;
            for (var i = 0; i < frames; i++)
            {
                var sum = 0f;
                var baseIdx = i * channels;
                for (var c = 0; c < channels; c++)
                {
                    sum += interleaved[baseIdx + c];
                }

                captureRing[(int)(w & CaptureRingMask)] = sum * inv;
                w++;
            }
        }

        Volatile.Write(ref captureWrite, w);
        dataReady.Set();
    }

    private void WorkerLoop()
    {
        while (running)
        {
            ProcessAvailable();
            if (running && Volatile.Read(ref captureRead) == Volatile.Read(ref captureWrite))
            {
                dataReady.WaitOne(20);
            }
        }
    }

    private void ProcessMonoInput(ReadOnlySpan<float> mono)
    {
        if (captureRate == AudioFormat.EngineRate)
        {
            for (var i = 0; i < mono.Length; i++)
            {
                Push48kSample(mono[i]);
            }

            return;
        }

        var step = (double)captureRate / AudioFormat.EngineRate;
        for (var i = 0; i < mono.Length; i++)
        {
            var current = mono[i];
            if (!hasPrevSample)
            {
                prevInputSample = current;
                hasPrevSample = true;
                continue;
            }

            while (resamplePhase < 1.0d)
            {
                var frac = (float)resamplePhase;
                var interpolated = prevInputSample + (current - prevInputSample) * frac;
                Push48kSample(interpolated);
                resamplePhase += step;
            }

            resamplePhase -= 1.0d;
            prevInputSample = current;
        }
    }

    private void Push48kSample(float sample)
    {
        frameIn[frameFill++] = sample;
        if (frameFill < FrameSamples)
        {
            return;
        }

        frameFill = 0;
        var tap = Volatile.Read(ref rawTap);
        tap?.Invoke(frameIn);

        var proc = Volatile.Read(ref suppressor);
        ReadOnlySpan<float> output;
        if (proc is not null)
        {
            proc(frameIn, frameOut);
            output = frameOut;
        }
        else
        {
            output = frameIn;
        }

        micPeak.Record(output);
        drift.Write(output);
    }
}
