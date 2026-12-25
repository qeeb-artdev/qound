using Qound.Core.Audio;
using Qound.Core.Voice;
using Qound.Tests.Audio;

namespace Qound.Tests.Voice;

public sealed class VoicePipelineTests
{
    [Fact]
    public void Stereo_44100_mic_becomes_mono_48000_frames()
    {
        using var pipeline = new VoicePipeline();
        var capture = new FakeCapture(sampleRate: 44100, channels: 2);
        var framesSeen = new List<int>();
        pipeline.Suppressor = (input, output) =>
        {
            framesSeen.Add(input.Length);
            input.CopyTo(output);
        };
        pipeline.Start(capture, useWorkerThread: false);

        // Push 100 ms of stereo 44.1 kHz (left=0.8, right=0.2 -> mono=0.5)
        var stereo = new float[4410 * 2];
        for (var i = 0; i < 4410; i++)
        {
            stereo[i * 2] = 0.8f;
            stereo[i * 2 + 1] = 0.2f;
        }

        capture.Push(stereo);
        pipeline.ProcessAvailable();

        Assert.NotEmpty(framesSeen);
        Assert.All(framesSeen, len => Assert.Equal(VoicePipeline.FrameSamples, len));
        Assert.InRange(framesSeen.Count, 9, 10); // ~100 ms -> 9-10 frames of 10 ms at 48 kHz

        var buf = new float[480 * 2];
        pipeline.Source.Read(buf);
        Assert.Equal(0.5f, buf[200], 1e-3f);
        Assert.Equal(0.5f, buf[201], 1e-3f);
        Assert.InRange(pipeline.TakeMicPeak(), 0.49f, 0.51f);
    }

    [Fact]
    public void Voice_reaches_others_only_and_others_slider_scales_clips_only()
    {
        var outputs = new FakeOutputs();
        var loader = new FakeLoader();
        loader.AddClip("clip.wav", frames: 4800, level: 0.4f);
        using var player = new ClipPlayer(outputs, loader);
        using var pipeline = new VoicePipeline();
        var capture = new FakeCapture(sampleRate: 48000, channels: 1);
        pipeline.Start(capture, useWorkerThread: false);

        player.SetVirtualMicDirectInput(pipeline.Source);
        player.Start();
        player.PersonalVolume = 0.5f;
        player.OthersVolume = 0.25f;
        pipeline.Source.Enabled = true;
        pipeline.Source.Volume = 0.5f;

        // Feed 40 ms of constant 0.6f voice
        var mic = new float[480 * 4];
        Array.Fill(mic, 0.6f);
        capture.Push(mic);
        pipeline.ProcessAvailable();

        // Play clip (0.4f) simultaneously
        player.Play(new ClipRequest("clip.wav", "Clip"));

        var sp = outputs.Speaker.Pull(480);
        var vm = outputs.VirtualMic!.Pull(480);

        // Speaker: clip only (0.4 * 0.5 = 0.2), NEVER mic voice!
        Assert.All(sp, s => Assert.Equal(0.2f, s, 1e-4f));

        // Virtual Mic: clip * Others (0.4 * 0.25 = 0.1) + voice * MicVoiceVolume (0.6 * 0.5 = 0.3) = 0.4!
        Assert.All(vm, s => Assert.Equal(0.4f, s, 1e-4f));

        // Turn Mic Voice off -> Virtual Mic gets clip * Others (0.1) only, Speaker still 0.2
        pipeline.Source.Enabled = false;
        var spOff = outputs.Speaker.Pull(480);
        var vmOff = outputs.VirtualMic.Pull(480);
        Assert.All(spOff, s => Assert.Equal(0.2f, s, 1e-4f));
        Assert.All(vmOff, s => Assert.Equal(0.1f, s, 1e-4f));
    }

    [Fact]
    public void Running_voice_pipeline_and_source_allocate_nothing()
    {
        using var pipeline = new VoicePipeline();
        var capture = new FakeCapture(sampleRate: 48000, channels: 2);
        pipeline.Start(capture, useWorkerThread: false);

        var mic = new float[480 * 2];
        Array.Fill(mic, 0.3f);
        var render = new float[480 * 2];

        // Warm up
        for (var i = 0; i < 10; i++)
        {
            capture.Push(mic);
            pipeline.ProcessAvailable();
            pipeline.Source.Read(render);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            capture.Push(mic);
            pipeline.ProcessAvailable();
            pipeline.Source.Read(render);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
    }

    private sealed class FakeCapture(int sampleRate, int channels) : IAudioCapture
    {
        private AudioCaptureHandler? handler;

        public event EventHandler? Invalidated;

        public int SampleRate { get; } = sampleRate;

        public int Channels { get; } = channels;

        public void Start(AudioCaptureHandler onSamples) => handler = onSamples;

        public void Stop() => handler = null;

        public void Push(ReadOnlySpan<float> samples) => handler?.Invoke(samples, 0);

        public void TriggerInvalidated() => Invalidated?.Invoke(this, EventArgs.Empty);

        public void Dispose() => handler = null;
    }
}
