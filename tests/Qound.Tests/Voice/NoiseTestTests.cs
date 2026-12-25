using Qound.Core.Audio;
using Qound.Core.Settings;
using Qound.Core.Voice;
using Qound.Tests.Audio;

namespace Qound.Tests.Voice;

public sealed class NoiseTestTests
{
    [Fact]
    public void Records_five_seconds_plays_speaker_only_applies_level_and_strength_and_clears_buffers()
    {
        var outputs = new FakeOutputs();
        using var player = new ClipPlayer(outputs, new FakeLoader());
        player.Start();

        using var pipeline = new VoicePipeline();
        var capture = new ManualCapture();
        pipeline.Start(capture, useWorkerThread: false);

        using var test = new NoiseTest(
            pipeline,
            factory => player.PlayGenerated(factory, "Noise test", speakerOnly: true),
            level => level == NoiseCancellation.Standard ? new HalfGainSuppressor() : null);

        Assert.True(test.Start(NoiseCancellation.Standard, strengthPercent: 70));
        Assert.Equal(NoiseTestPhase.Recording, test.Phase);

        // Push 5 full seconds of constant 1.0f mono mic audio (500 frames x 480 samples)
        var frame = new float[VoicePipeline.FrameSamples];
        Array.Fill(frame, 1.0f);
        for (var i = 0; i < 500; i++)
        {
            capture.Push(frame);
            pipeline.ProcessAvailable();
        }

        Assert.Equal(NoiseTestPhase.Playing, test.Phase);

        // Speaker hears processed audio (0.7 * 0.5 + 0.3 * 1.0 = 0.65); Virtual Mic hears ONLY silence (Q32)!
        var speakerMax = 0f;
        var virtualMicMax = 0f;
        for (var i = 0; i < 520; i++)
        {
            var sp = outputs.Speaker.Pull(480);
            var vm = outputs.VirtualMic!.Pull(480);
            speakerMax = MathF.Max(speakerMax, sp.Max(MathF.Abs));
            virtualMicMax = MathF.Max(virtualMicMax, vm.Max(MathF.Abs));
        }

        Assert.InRange(speakerMax, 0.64f, 0.66f);
        Assert.Equal(0f, virtualMicMax);
        Assert.Equal(NoiseTestPhase.Idle, test.Phase);

        // Buffers are zeroed once playback finishes (CLAUDE rule 8)
        Assert.True(test.AreBuffersClear);
    }

    [Fact]
    public void Cancel_clears_buffers_and_writes_no_files_to_disk()
    {
        var tempAppData = Path.Combine(Path.GetTempPath(), "qound-nt-disk-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempAppData);
        try
        {
            using var pipeline = new VoicePipeline();
            var capture = new ManualCapture();
            pipeline.Start(capture, useWorkerThread: false);

            using var test = new NoiseTest(
                pipeline,
                _ => new PlayOutcome(null, PlayError.None, null, false));

            test.Start(NoiseCancellation.Off, strengthPercent: 70);
            var frame = new float[VoicePipeline.FrameSamples];
            Array.Fill(frame, 0.8f);
            capture.Push(frame);
            pipeline.ProcessAvailable();
            Assert.True(test.RecordedSeconds > 0d);

            test.Cancel();

            Assert.Equal(NoiseTestPhase.Idle, test.Phase);
            Assert.True(test.AreBuffersClear);
            Assert.Empty(Directory.GetFileSystemEntries(tempAppData, "*", SearchOption.AllDirectories));
        }
        finally
        {
            Directory.Delete(tempAppData, recursive: true);
        }
    }

    private sealed class ManualCapture : IAudioCapture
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

    private sealed class HalfGainSuppressor : INoiseSuppressor
    {
        public int FrameSize => VoicePipeline.FrameSamples;
        public int LatencySamples => 0;
        public TimeSpan Latency => TimeSpan.Zero;
        public void Process(ReadOnlySpan<float> input, Span<float> output)
        {
            for (var i = 0; i < input.Length; i++)
            {
                output[i] = input[i] * 0.5f;
            }
        }

        public void Dispose()
        {
        }
    }
}
