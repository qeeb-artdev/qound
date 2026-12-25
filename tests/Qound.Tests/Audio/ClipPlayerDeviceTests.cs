using Qound.Core.Audio;
using Qound.Core.Devices;

namespace Qound.Tests.Audio;

public sealed class ClipPlayerDeviceTests
{
    private static readonly AudioDevice SpeakerA = new("sp-a", "Speaker A", DeviceFlow.Output);
    private static readonly AudioDevice SpeakerB = new("sp-b", "Speaker B", DeviceFlow.Output);
    private static readonly AudioDevice CableIn = new("vb-in", VirtualMicFinder.VbCableExactName, DeviceFlow.Output);

    [Fact]
    public void Virtual_mic_can_be_added_after_start_and_removed_while_playing()
    {
        var factory = new FakeRendererFactory();
        var loader = new FakeLoader();
        loader.AddClip("a.wav", frames: 1000, level: 0.5f);
        using var player = new ClipPlayer(factory, loader);

        player.Start(SpeakerA, null);
        Assert.True(player.HasSpeaker);
        Assert.False(player.VirtualMicAvailable);

        // Add virtual mic after Start
        player.UseVirtualMic(CableIn);
        Assert.True(player.VirtualMicAvailable);

        var playback = player.Play(new ClipRequest("a.wav", "A")).Playback!;
        var spRenderer = factory.LastFor(SpeakerA.Id);
        var vmRenderer = factory.LastFor(CableIn.Id);

        Assert.All(spRenderer.Pull(300), s => Assert.Equal(0.5f, s, 1e-5f));
        Assert.All(vmRenderer.Pull(300), s => Assert.Equal(0.5f, s, 1e-5f));

        // Remove virtual mic mid-clip: playback continues on Speaker and still fires Finished when Speaker ends!
        player.UseVirtualMic(null);
        Assert.False(player.VirtualMicAvailable);
        Assert.True(vmRenderer.Disposed);

        Assert.All(spRenderer.Pull(700), s => Assert.Equal(0.5f, s, 1e-5f));
        Assert.All(spRenderer.Pull(10), s => Assert.Equal(0f, s, 1e-5f));
        Assert.True(playback.IsFinished);
        Assert.Equal(0, player.ActiveCount);
    }

    [Fact]
    public void Starts_without_speaker_and_swaps_speaker_mid_clip()
    {
        var factory = new FakeRendererFactory();
        var loader = new FakeLoader();
        loader.AddClip("a.wav", frames: 1000, level: 0.5f);
        using var player = new ClipPlayer(factory, loader);

        // Q37: starts without throwing even if there is no speaker
        player.Start(null, null);
        Assert.False(player.HasSpeaker);
        var noSpeakerOutcome = player.Play(new ClipRequest("a.wav", "A"));
        Assert.Equal(PlayError.NoSpeaker, noSpeakerOutcome.Error);
        Assert.Equal(AudioMessages.NoSpeaker, noSpeakerOutcome.Message);

        // Speaker arrives later, plays, and hot-swaps to SpeakerB mid-clip
        player.UseSpeaker(SpeakerA);
        var playback = player.Play(new ClipRequest("a.wav", "A")).Playback!;
        Assert.All(factory.LastFor(SpeakerA.Id).Pull(400), s => Assert.Equal(0.5f, s, 1e-5f));

        player.UseSpeaker(SpeakerB);
        Assert.True(factory.LastFor(SpeakerA.Id).Disposed);
        Assert.All(factory.LastFor(SpeakerB.Id).Pull(600), s => Assert.Equal(0.5f, s, 1e-5f));
        Assert.All(factory.LastFor(SpeakerB.Id).Pull(10), s => Assert.Equal(0f, s, 1e-5f));
        Assert.True(playback.IsFinished);
    }

    private sealed class FakeRendererFactory : IRendererFactory
    {
        private readonly Dictionary<string, FakeRenderer> created = [];

        public IAudioRenderer Open(AudioDevice device)
        {
            var renderer = new FakeRenderer(48000);
            created[device.Id] = renderer;
            return renderer;
        }

        public FakeRenderer LastFor(string deviceId) => created[deviceId];
    }
}
