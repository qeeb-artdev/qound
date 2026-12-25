using Qound.Core.Settings;
using Qound.Core.Voice;

namespace Qound.Tests.Voice;

public sealed class NoiseModeSwitcherTests
{
    [Fact]
    public void Switch_happens_between_frames_with_smooth_crossfade_and_no_step()
    {
        using var switcher = new NoiseModeSwitcher(
            standard: new GainSuppressor(0.2f),
            highQuality: null,
            initialMode: NoiseCancellation.Off,
            initialStrength: 1f);

        var input = new float[VoicePipeline.FrameSamples];
        Array.Fill(input, 1.0f);
        var frame1 = new float[VoicePipeline.FrameSamples];
        var frame2 = new float[VoicePipeline.FrameSamples];
        var frame3 = new float[VoicePipeline.FrameSamples];

        switcher.ProcessFrame(input, frame1);
        Assert.All(frame1, s => Assert.Equal(1.0f, s, 1e-5f));

        switcher.RequestMode(NoiseCancellation.Standard);
        switcher.ProcessFrame(input, frame2);

        // Crossfade smoothly ramps from ~1.0 down to 0.2 across the 480 samples (no abrupt step!)
        Assert.InRange(frame2[0], 0.99f, 1.0f);
        Assert.InRange(frame2[239], 0.58f, 0.62f);
        Assert.Equal(0.2f, frame2[^1], 1e-4f);
        for (var i = 1; i < frame2.Length; i++)
        {
            Assert.True(MathF.Abs(frame2[i] - frame2[i - 1]) < 0.01f);
        }

        // Next frame runs steadily in Standard
        switcher.ProcessFrame(input, frame3);
        Assert.All(frame3, s => Assert.Equal(0.2f, s, 1e-5f));
        Assert.Equal(NoiseCancellation.Standard, switcher.ActiveMode);
    }

    private sealed class GainSuppressor(float gain) : INoiseSuppressor
    {
        public int FrameSize => VoicePipeline.FrameSamples;
        public int LatencySamples => 0;
        public TimeSpan Latency => TimeSpan.Zero;
        public void Process(ReadOnlySpan<float> input, Span<float> output)
        {
            for (var i = 0; i < input.Length; i++)
            {
                output[i] = input[i] * gain;
            }
        }

        public void Dispose()
        {
        }
    }
}
