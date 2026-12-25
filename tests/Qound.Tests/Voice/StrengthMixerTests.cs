using Qound.Core.Voice;

namespace Qound.Tests.Voice;

public sealed class StrengthMixerTests
{
    [Fact]
    public void Strength_100_gives_processed_only()
    {
        var mixer = new StrengthMixer(latencySamples: 4);
        var original = new float[] { 1f, 1f, 1f, 1f };
        var processed = new float[] { 0.2f, 0.3f, 0.4f, 0.5f };
        var output = new float[4];

        mixer.Mix(original, processed, output, strength: 1f);

        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(processed[i], output[i], 1e-5f);
        }
    }

    [Fact]
    public void Strength_0_gives_original_delayed_by_latency()
    {
        var mixer = new StrengthMixer(latencySamples: 3);
        var original = new float[] { 1f, 0f, 0f, 0f, 0f, 0f };
        var processed = new float[6];
        var output = new float[6];

        mixer.Mix(original, processed, output, strength: 0f);

        Assert.Equal(0f, output[0], 1e-5f);
        Assert.Equal(0f, output[1], 1e-5f);
        Assert.Equal(0f, output[2], 1e-5f);
        Assert.Equal(1f, output[3], 1e-5f);
        Assert.Equal(0f, output[4], 1e-5f);
    }

    [Fact]
    public void Strength_70_mixes_70_30_and_keeps_impulse_aligned()
    {
        var mixer = new StrengthMixer(latencySamples: 2);
        var original = new float[] { 1f, 0f, 0f, 0f };
        // Processed copy also has a 2-sample algorithmic latency, so impulse arrives at index 2 in both!
        var processed = new float[] { 0f, 0f, 0.5f, 0f };
        var output = new float[4];

        mixer.Mix(original, processed, output, strength: 0.7f);

        // Single aligned impulse at index 2 (0.7 * 0.5 + 0.3 * 1.0 = 0.65), zero double-echo elsewhere!
        Assert.Equal(0f, output[0], 1e-5f);
        Assert.Equal(0f, output[1], 1e-5f);
        Assert.Equal(0.65f, output[2], 1e-5f);
        Assert.Equal(0f, output[3], 1e-5f);
    }
}
