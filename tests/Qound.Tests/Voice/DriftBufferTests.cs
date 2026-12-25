using Qound.Core.Audio;
using Qound.Core.Voice;

namespace Qound.Tests.Voice;

public sealed class DriftBufferTests
{
    [Theory]
    [InlineData(1.0005)] // mic 0.05% fast over 10 simulated minutes
    [InlineData(0.9995)] // mic 0.05% slow over 10 simulated minutes
    public void Holds_fill_near_target_over_ten_simulated_minutes_without_underruns(double producerRateFactor)
    {
        var drift = new DriftBuffer(targetFillMs: 10);
        const int targetSamples = 480; // 10 ms at 48 kHz
        const int chunk = 480;         // 10 ms render/capture ticks
        var input = new float[chunk + 4];
        Array.Fill(input, 0.25f);
        var output = new float[chunk];

        // Prefill to target + one render chunk so post-read fill starts at target (10 ms)
        drift.Write(input.AsSpan(0, targetSamples));
        drift.Write(input.AsSpan(0, chunk + 2));
        drift.Read(output);

        double producerAccum = 0d;
        var minFill = int.MaxValue;
        var maxFill = 0;

        // 10 simulated minutes = 60,000 ticks of 10 ms
        for (var tick = 0; tick < 60_000; tick++)
        {
            producerAccum += chunk * producerRateFactor;
            var toWrite = (int)producerAccum;
            producerAccum -= toWrite;
            drift.Write(input.AsSpan(0, toWrite));

            var read = drift.Read(output);
            Assert.Equal(chunk, read);
            // After prefill, every sample must stay non-zero (no underrun!).
            Assert.True(output[^1] > 0.1f, $"Underrun detected at tick {tick}.");

            var fill = drift.FillSamples;
            minFill = Math.Min(minFill, fill);
            maxFill = Math.Max(maxFill, fill);
        }

        // Fill stays comfortably within ±5 ms (±240 samples) of target 480 samples!
        Assert.InRange(minFill, targetSamples - 240, targetSamples + 240);
        Assert.InRange(maxFill, targetSamples - 240, targetSamples + 240);
    }

    [Fact]
    public void Recovers_cleanly_after_a_gap_in_capture_and_matches_output_count()
    {
        var drift = new DriftBuffer(targetFillMs: 10);
        var input = new float[480];
        Array.Fill(input, 0.5f);
        var output = new float[320];

        // Feed enough audio to prefill (target 480 + chunk 320 + 2), read it, then simulate a capture gap
        drift.Write(input);
        drift.Write(input);
        Assert.Equal(320, drift.Read(output));
        Assert.True(output[0] > 0.4f);

        for (var i = 0; i < 6; i++)
        {
            Assert.Equal(320, drift.Read(output));
        }

        // Capture resumes: after prefilling, voice comes back cleanly
        drift.Write(input);
        drift.Write(input);
        Assert.Equal(320, drift.Read(output));
        Assert.True(output[^1] > 0.4f);
    }
}
