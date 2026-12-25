using Qound.Core.Audio;

namespace Qound.Tests.Audio;

public sealed class TestChimeTests
{
    [Fact]
    public void Chime_is_two_seconds_and_ends()
    {
        using var chime = new TestChime(AudioFormat.EngineRate);
        var buffer = new float[960 * 2];
        var totalSamples = 0;
        var maxSample = 0f;

        while (true)
        {
            var got = chime.Read(buffer);
            if (got == 0)
            {
                break;
            }

            totalSamples += got;
            for (var i = 0; i < got; i++)
            {
                maxSample = MathF.Max(maxSample, MathF.Abs(buffer[i]));
            }
        }

        Assert.Equal(TimeSpan.FromSeconds(2), chime.Duration);
        Assert.Equal(AudioFormat.EngineRate * 2 * AudioFormat.Channels, totalSamples);
        Assert.True(maxSample > 0.1f && maxSample <= 0.3f);
    }

    [Fact]
    public void Test_plays_once_to_both_outputs()
    {
        var outputs = new FakeOutputs();
        using var player = new ClipPlayer(outputs, new FakeLoader());
        player.Start();

        var outcome = player.PlayGenerated(() => new TestChime(), "Test");
        Assert.True(outcome.Started);

        var spPeak = 0f;
        var vmPeak = 0f;
        for (var i = 0; i < 105; i++)
        {
            var sp = outputs.Speaker.Pull(1000);
            var vm = outputs.VirtualMic!.Pull(1000);
            spPeak = MathF.Max(spPeak, sp.Max(MathF.Abs));
            vmPeak = MathF.Max(vmPeak, vm.Max(MathF.Abs));
        }

        Assert.True(spPeak > 0.1f);
        Assert.True(vmPeak > 0.1f);
        Assert.True(outcome.Playback!.IsFinished);
        Assert.Equal(0, player.ActiveCount);
    }
}
