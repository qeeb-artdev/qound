using NAudio.Wave;
using Qound.Core.Audio;
using Qound.Core.Audio.Wasapi;
using Qound.Core.Devices;
using Qound.Core.Voice;
using Xunit.Abstractions;

namespace Qound.Tests.Voice;

/// <summary>
/// Opt-in latency measurement harness (Q40). Run with:
/// <c>$env:QOUND_LATENCY_TEST="1"; dotnet test --filter LatencyHarness</c>
/// All audio stays in memory and is discarded immediately (CLAUDE rule 8).
/// </summary>
public sealed class LatencyTestFactAttribute : FactAttribute
{
    public const string Variable = "QOUND_LATENCY_TEST";

    public LatencyTestFactAttribute()
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable(Variable) != "1")
        {
            Skip = $"Measures live acoustic voice latency. Set {Variable}=1 on Windows with VB-CABLE to run it.";
        }
    }
}

public sealed class LatencyHarnessTests(ITestOutputHelper output)
{
    [Fact]
    public void Internal_voice_pipeline_latency_stays_within_v1_budget()
    {
        // Deterministic impulse measurement through VoicePipeline + DriftBuffer (Off path).
        using var pipeline = new VoicePipeline();
        var capture = new ImpulseCapture();
        pipeline.Start(capture, useWorkerThread: false);

        const int chunk = VoicePipeline.FrameSamples; // 480 samples = 10 ms
        var silence = new float[chunk];
        var impulse = new float[chunk];
        impulse[0] = 1f;
        var render = new float[chunk * 2];

        // Prefill with 30 ms of silence
        for (var i = 0; i < 3; i++)
        {
            capture.Push(silence);
            pipeline.ProcessAvailable();
            pipeline.Source.Read(render);
        }

        // Inject impulse at sample 0 of tick 0 and count samples until it emerges on VoiceSource
        capture.Push(impulse);
        pipeline.ProcessAvailable();

        var delaySamples = -1;
        for (var tick = 0; tick < 10 && delaySamples < 0; tick++)
        {
            if (tick > 0)
            {
                capture.Push(silence);
                pipeline.ProcessAvailable();
            }

            pipeline.Source.Read(render);
            for (var i = 0; i < chunk; i++)
            {
                if (MathF.Abs(render[i * 2]) > 0.5f)
                {
                    delaySamples = tick * chunk + i;
                    break;
                }
            }
        }

        Assert.True(delaySamples >= 0, "Impulse did not emerge from VoiceSource.");
        var delayMs = delaySamples * 1000d / AudioFormat.EngineRate;
        output.WriteLine($"Internal Off voice path delay: {delayMs:F1} ms ({delaySamples} samples)");
        Assert.InRange(delayMs, 5d, 30d); // target ~10-20 ms internal before WASAPI render buffer
    }

    [LatencyTestFact]
    public void Measures_acoustic_end_to_end_voice_latency_over_20_clicks()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var catalog = new MMDeviceCatalog();
        var virtualPair = VirtualMicFinder.Find(catalog.Outputs, catalog.Inputs);
        Assert.NotNull(virtualPair?.RecordingDevice);
        Assert.NotNull(catalog.DefaultOutput);
        Assert.NotNull(catalog.DefaultInput);

        using var player = new ClipPlayer(new WasapiRendererFactory(), new NAudioClipLoader());
        using var pipeline = new VoicePipeline();
        player.SetVirtualMicDirectInput(pipeline.Source);
        player.Start(catalog.DefaultOutput, virtualPair.PlaybackDevice);

        var captureFactory = new WasapiCaptureFactory();
        using var micCapture = captureFactory.Open(catalog.DefaultInput);
        using var cableOutCapture = captureFactory.Open(virtualPair.RecordingDevice);

        var micOnsets = new List<long>();
        var cableOnsets = new List<long>();
        var micLock = new object();
        var cableLock = new object();

        pipeline.RawTap = frame =>
        {
            for (var i = 0; i < frame.Length; i++)
            {
                if (MathF.Abs(frame[i]) > 0.15f)
                {
                    lock (micLock)
                    {
                        micOnsets.Add(System.Diagnostics.Stopwatch.GetTimestamp());
                    }

                    break;
                }
            }
        };

        cableOutCapture.Start((samples, qpc) =>
        {
            for (var i = 0; i < samples.Length; i++)
            {
                if (MathF.Abs(samples[i]) > 0.10f)
                {
                    lock (cableLock)
                    {
                        cableOnsets.Add(qpc);
                    }

                    break;
                }
            }
        });

        pipeline.Start(micCapture);
        Thread.Sleep(250);

        var latenciesMs = new List<double>();
        for (var i = 0; i < 20; i++)
        {
            lock (micLock)
            {
                micOnsets.Clear();
            }

            lock (cableLock)
            {
                cableOnsets.Clear();
            }

            player.PlayGenerated(() => new ClickStream(), "Click", speakerOnly: true);
            Thread.Sleep(1000);

            lock (micLock)
            lock (cableLock)
            {
                if (micOnsets.Count > 0 && cableOnsets.Count > 0)
                {
                    var deltaTicks = cableOnsets[0] - micOnsets[0];
                    var ms = deltaTicks * 1000d / System.Diagnostics.Stopwatch.Frequency;
                    if (ms > 0 && ms < 500)
                    {
                        latenciesMs.Add(ms);
                    }
                }
            }
        }

        output.WriteLine($"Measured {latenciesMs.Count}/20 clicks.");
        if (latenciesMs.Count > 0)
        {
            latenciesMs.Sort();
            var median = latenciesMs[latenciesMs.Count / 2];
            var max = latenciesMs[^1];
            output.WriteLine($"Acoustic voice latency (Qound + VB-CABLE): median={median:F1} ms, max={max:F1} ms");
        }
    }

    private sealed class ImpulseCapture : IAudioCapture
    {
        private AudioCaptureHandler? handler;
        public event EventHandler? Invalidated { add { } remove { } }
        public int SampleRate => AudioFormat.EngineRate;
        public int Channels => 1;
        public void Start(AudioCaptureHandler onSamples) => handler = onSamples;
        public void Stop() => handler = null;
        public void Push(ReadOnlySpan<float> samples) => handler?.Invoke(samples, 0);
        public void Dispose() => handler = null;
    }

    private sealed class ClickStream : IClipStream
    {
        private int remaining = 240; // 5 ms click at 48 kHz
        public WaveFormat WaveFormat => AudioFormat.Engine;
        public TimeSpan? Duration => TimeSpan.FromMilliseconds(5);
        public int Read(Span<float> buffer)
        {
            var frames = Math.Min(remaining, buffer.Length / 2);
            if (frames <= 0)
            {
                return 0;
            }

            for (var i = 0; i < frames; i++)
            {
                var s = MathF.Sin(2f * MathF.PI * 1000f * i / AudioFormat.EngineRate) * 0.8f;
                buffer[i * 2] = s;
                buffer[i * 2 + 1] = s;
            }

            remaining -= frames;
            return frames * 2;
        }

        public void Dispose()
        {
        }
    }
}
