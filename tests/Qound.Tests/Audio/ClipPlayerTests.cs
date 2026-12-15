using Qound.Core.Audio;

namespace Qound.Tests.Audio;

public class ClipPlayerTests
{
    private const float Tolerance = 1e-6f;

    private static (ClipPlayer Player, FakeOutputs Outputs, FakeLoader Loader) Create(int? virtualMicRate = 48000)
    {
        var outputs = new FakeOutputs(48000, virtualMicRate);
        var loader = new FakeLoader();
        var player = new ClipPlayer(outputs, loader);
        player.Start();
        return (player, outputs, loader);
    }

    private static void AssertAll(float[] samples, float expected) =>
        Assert.All(samples, s => Assert.Equal(expected, s, Tolerance));

    [Fact]
    public void Play_sends_the_clip_to_speaker_and_virtual_mic_at_the_same_time()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", frames: 100, level: 0.5f);

        var outcome = player.Play(new ClipRequest("a.wav", "A"));

        Assert.True(outcome.Started);
        Assert.Equal(PlayError.None, outcome.Error);
        Assert.False(outcome.VirtualMicMissing);
        AssertAll(outputs.Speaker.Pull(50), 0.5f);
        AssertAll(outputs.VirtualMic!.Pull(50), 0.5f);
    }

    [Fact]
    public void Start_opens_each_output_once_and_a_play_opens_no_device()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", 10, 0.5f);

        player.Play(new ClipRequest("a.wav", "A"));
        player.Play(new ClipRequest("a.wav", "A"));
        player.Play(new ClipRequest("a.wav", "A"));
        player.Start();

        Assert.Equal(1, outputs.SpeakerOpens);
        Assert.Equal(1, outputs.VirtualMicOpens);
        Assert.Equal(1, outputs.Speaker.StartCount);
        Assert.Equal(1, outputs.VirtualMic!.StartCount);
    }

    [Fact]
    public void Each_output_gets_the_clip_at_its_own_sample_rate()
    {
        var outputs = new FakeOutputs(speakerRate: 48000, virtualMicRate: 44100);
        var loader = new FakeLoader();
        using var player = new ClipPlayer(outputs, loader);
        player.Start();
        loader.AddClip("a.wav", 10, 0.5f);

        player.Play(new ClipRequest("a.wav", "A"));

        Assert.Equal(new[] { ("a.wav", 48000), ("a.wav", 44100) }, loader.Opens);
    }

    [Fact]
    public void Clip_plays_once_then_stays_silent_with_no_loop()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", frames: 100, level: 0.5f);
        var playback = player.Play(new ClipRequest("a.wav", "A")).Playback!;

        var speaker = outputs.Speaker.Pull(150);
        var virtualMic = outputs.VirtualMic!.Pull(150);

        AssertAll(speaker[..200], 0.5f);
        AssertAll(speaker[200..], 0f);
        AssertAll(virtualMic[..200], 0.5f);
        AssertAll(virtualMic[200..], 0f);

        // Much later: still silence, the clip did not start again.
        AssertAll(outputs.Speaker.Pull(1000), 0f);
        AssertAll(outputs.VirtualMic.Pull(1000), 0f);
        Assert.True(playback.IsFinished);
        Assert.Equal(0, player.ActiveCount);
    }

    [Fact]
    public void A_decoder_that_returns_short_reads_still_plays_the_whole_clip()
    {
        var (player, outputs, loader) = Create();
        loader.AddChunky("a.wav", frames: 100, level: 0.5f, maxFramesPerRead: 7);
        var playback = player.Play(new ClipRequest("a.wav", "A")).Playback!;

        var speaker = outputs.Speaker.Pull(150);

        AssertAll(speaker[..200], 0.5f);
        AssertAll(speaker[200..], 0f);
        outputs.VirtualMic!.Pull(150);
        Assert.True(playback.IsFinished);
    }

    [Fact]
    public void Finished_is_raised_once_after_the_clip_ends_on_both_outputs()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", frames: 100, level: 0.5f);
        var playback = player.Play(new ClipRequest("a.wav", "A")).Playback!;
        var finished = 0;
        playback.Finished += (_, _) => finished++;

        outputs.Speaker.Pull(200);
        Assert.Equal(0, finished);
        Assert.False(playback.IsFinished);

        outputs.VirtualMic!.Pull(200);
        outputs.Speaker.Pull(200);
        outputs.VirtualMic.Pull(200);

        Assert.Equal(1, finished);
        Assert.True(playback.IsFinished);
        Assert.All(loader.Streams, s => Assert.True(s.Disposed));
    }

    [Fact]
    public void Volume_is_output_volume_times_clip_volume()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", 100, 0.5f);
        player.PersonalVolume = 0.5f;
        player.OthersVolume = 0.25f;

        player.Play(new ClipRequest("a.wav", "A", Volume: 1.2f));

        AssertAll(outputs.Speaker.Pull(10), 0.5f * 0.5f * 1.2f);
        AssertAll(outputs.VirtualMic!.Pull(10), 0.5f * 0.25f * 1.2f);
    }

    [Fact]
    public void Volume_changes_apply_mid_clip()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", 100, 0.5f);
        var playback = player.Play(new ClipRequest("a.wav", "A")).Playback!;
        AssertAll(outputs.Speaker.Pull(10), 0.5f);

        player.PersonalVolume = 0.5f;
        AssertAll(outputs.Speaker.Pull(10), 0.25f);

        playback.Volume = 0.5f;
        AssertAll(outputs.Speaker.Pull(10), 0.125f);
        AssertAll(outputs.VirtualMic!.Pull(10), 0.25f);
    }

    [Fact]
    public void Volumes_are_kept_in_range()
    {
        var (player, _, loader) = Create();
        loader.AddClip("a.wav", 100, 0.5f);

        player.PersonalVolume = 2f;
        player.OthersVolume = -1f;
        var playback = player.Play(new ClipRequest("a.wav", "A", Volume: 3f)).Playback!;

        Assert.Equal(1f, player.PersonalVolume);
        Assert.Equal(0f, player.OthersVolume);
        Assert.Equal(1.5f, playback.Volume);
    }

    [Fact]
    public void Several_clips_play_together_and_are_mixed()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", 100, 0.2f);
        loader.AddClip("b.wav", 50, 0.3f);

        player.Play(new ClipRequest("a.wav", "A"));
        player.Play(new ClipRequest("b.wav", "B"));
        Assert.Equal(2, player.ActiveCount);

        var speaker = outputs.Speaker.Pull(100);
        AssertAll(speaker[..100], 0.5f); // both
        AssertAll(speaker[100..], 0.2f); // B has ended, A goes on
        AssertAll(outputs.VirtualMic!.Pull(100)[..100], 0.5f);
    }

    [Fact]
    public void Stop_silences_both_outputs_and_raises_finished()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", 1000, 0.5f);
        var playback = player.Play(new ClipRequest("a.wav", "A")).Playback!;
        var finished = 0;
        playback.Finished += (_, _) => finished++;
        outputs.Speaker.Pull(10);

        playback.Stop();

        AssertAll(outputs.Speaker.Pull(10), 0f);
        AssertAll(outputs.VirtualMic!.Pull(10), 0f);
        Assert.Equal(1, finished);
        Assert.Equal(0, player.ActiveCount);
        Assert.All(loader.Streams, s => Assert.True(s.Disposed));
    }

    [Fact]
    public void StopAll_stops_every_clip()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", 1000, 0.2f);
        loader.AddClip("b.wav", 1000, 0.3f);
        var a = player.Play(new ClipRequest("a.wav", "A")).Playback!;
        var b = player.Play(new ClipRequest("b.wav", "B")).Playback!;

        player.StopAll();

        AssertAll(outputs.Speaker.Pull(10), 0f);
        AssertAll(outputs.VirtualMic!.Pull(10), 0f);
        Assert.True(a.IsFinished);
        Assert.True(b.IsFinished);
    }

    [Fact]
    public void Without_a_virtual_mic_the_clip_plays_to_the_speaker_only()
    {
        var (player, outputs, loader) = Create(virtualMicRate: null);
        loader.AddClip("a.wav", 100, 0.5f);

        var outcome = player.Play(new ClipRequest("a.wav", "A"));

        Assert.False(player.VirtualMicAvailable);
        Assert.True(outcome.Started);
        Assert.True(outcome.VirtualMicMissing);
        Assert.Single(loader.Opens);
        AssertAll(outputs.Speaker.Pull(100), 0.5f);
        outputs.Speaker.Pull(10);
        Assert.True(outcome.Playback!.IsFinished);
    }

    [Fact]
    public void Missing_file_does_not_play_and_gives_the_spec_message()
    {
        var (player, outputs, loader) = Create();
        loader.AddMissing("gone.wav");

        var outcome = player.Play(new ClipRequest("gone.wav", "Gone"));

        Assert.False(outcome.Started);
        Assert.Equal(PlayError.FileMissing, outcome.Error);
        Assert.Equal("File missing. Remove it or add it again.", outcome.Message);
        Assert.Equal(0, player.ActiveCount);
        AssertAll(outputs.Speaker.Pull(10), 0f);
    }

    [Fact]
    public void Damaged_file_does_not_play_and_gives_the_spec_message()
    {
        var (player, _, loader) = Create();
        loader.AddDamaged("bad.wav");

        var outcome = player.Play(new ClipRequest("bad.wav", "Airhorn"));

        Assert.False(outcome.Started);
        Assert.Equal(PlayError.CannotDecode, outcome.Error);
        Assert.Equal("Airhorn can't be played. The file may be damaged.", outcome.Message);
    }

    [Fact]
    public void If_one_output_cannot_open_the_clip_nothing_plays_anywhere()
    {
        var outputs = new FakeOutputs(speakerRate: 48000, virtualMicRate: 44100);
        var loader = new FakeLoader();
        using var player = new ClipPlayer(outputs, loader);
        player.Start();
        loader.AddDamagedAtRate("a.wav", badRate: 44100, frames: 100, level: 0.5f);

        var outcome = player.Play(new ClipRequest("a.wav", "A"));

        Assert.Equal(PlayError.CannotDecode, outcome.Error);
        Assert.True(Assert.Single(loader.Streams).Disposed);
        AssertAll(outputs.Speaker.Pull(10), 0f);
    }

    [Fact]
    public void A_clip_not_converted_to_stereo_is_refused()
    {
        var (player, _, loader) = Create();
        loader.AddMono("mono.wav", 100, 0.5f);

        var outcome = player.Play(new ClipRequest("mono.wav", "Mono"));

        Assert.Equal(PlayError.CannotDecode, outcome.Error);
        Assert.All(loader.Streams, s => Assert.True(s.Disposed));
    }

    [Fact]
    public void Play_before_start_throws()
    {
        var player = new ClipPlayer(new FakeOutputs(), new FakeLoader());

        Assert.Throws<InvalidOperationException>(() => player.Play(new ClipRequest("a.wav", "A")));
    }

    [Fact]
    public void Dispose_closes_both_outputs()
    {
        var (player, outputs, _) = Create();

        player.Dispose();

        Assert.True(outputs.Speaker.Disposed);
        Assert.True(outputs.VirtualMic!.Disposed);
    }
}
