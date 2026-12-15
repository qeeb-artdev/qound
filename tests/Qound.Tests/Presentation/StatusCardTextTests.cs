using Qound.Core.Presentation;
using Qound.Core.Settings;

namespace Qound.Tests.Presentation;

public sealed class StatusCardTextTests
{
    [Fact]
    public void Ready_shows_cable_output_and_ready_with_the_noise_level()
    {
        var text = StatusCardText.For(StatusCardState.Ready, NoiseCancellation.Standard);

        Assert.Equal(new StatusCardText("Virtual mic", "CABLE Output", "Ready · NC Standard", IsOk: true), text);
    }

    [Theory]
    [InlineData(NoiseCancellation.Off, "Ready · NC Off")]
    [InlineData(NoiseCancellation.Standard, "Ready · NC Standard")]
    [InlineData(NoiseCancellation.HighQuality, "Ready · NC High quality")]
    public void Ready_names_each_noise_level(NoiseCancellation noise, string detail)
    {
        Assert.Equal(detail, StatusCardText.For(StatusCardState.Ready, noise).Detail);
    }

    [Fact]
    public void No_virtual_mic_shows_the_spec_text_and_no_dot()
    {
        var text = StatusCardText.For(StatusCardState.NoVirtualMic, NoiseCancellation.Standard);

        Assert.Equal(new StatusCardText("Virtual mic", "No virtual mic", null, IsOk: false), text);
    }

    [Fact]
    public void Virtual_mic_not_found_shows_the_spec_text_and_no_dot()
    {
        var text = StatusCardText.For(StatusCardState.VirtualMicNotFound, NoiseCancellation.Standard);

        Assert.Equal(new StatusCardText("Virtual mic", "Virtual mic not found", null, IsOk: false), text);
    }

    [Theory]
    [InlineData(StatusCardState.Ready)]
    [InlineData(StatusCardState.NoVirtualMic)]
    [InlineData(StatusCardState.VirtualMicNotFound)]
    public void Nothing_says_live_until_mic_voice_runs(StatusCardState state)
    {
        var text = StatusCardText.For(state, NoiseCancellation.Standard);

        Assert.DoesNotContain("Live", text.Title + " " + text.Detail);
    }
}
