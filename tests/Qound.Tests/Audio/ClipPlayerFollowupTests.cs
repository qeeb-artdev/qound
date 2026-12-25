using Qound.Core.Audio;
using Qound.Core.Settings;

namespace Qound.Tests.Audio;

/// <summary>Clip identity and the "pressed again" rule, position and duration, peaks, and the fixed 48 kHz rate.</summary>
public class ClipPlayerFollowupTests
{
    private const float Tolerance = 1e-6f;

    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();

    private static (ClipPlayer Player, FakeOutputs Outputs, FakeLoader Loader) Create(
        PlayingClipRule rule = PlayingClipRule.Restart, int speakerRate = 48000, int? virtualMicRate = 48000)
    {
        var outputs = new FakeOutputs(speakerRate, virtualMicRate);
        var loader = new FakeLoader();
        var player = new ClipPlayer(outputs, loader) { PlayingClipRule = rule };
        player.Start();
        return (player, outputs, loader);
    }

    private static ClipRequest Request(string path, Guid id) => new(path, path) { ClipId = id };

    private static void AssertAll(float[] samples, float expected) =>
        Assert.All(samples, s => Assert.Equal(expected, s, Tolerance));

    private static void PullBoth(FakeOutputs outputs, int frames)
    {
        outputs.Speaker.Pull(frames);
        outputs.VirtualMic?.Pull(frames);
    }

    [Fact]
    public void Pressing_a_playing_clip_restarts_it_by_default()
    {
        var outputs = new FakeOutputs();
        using var player = new ClipPlayer(outputs, new FakeLoader());
        Assert.Equal(PlayingClipRule.Restart, player.PlayingClipRule);

        var (restart, o, loader) = Create();
        loader.AddClip("a.wav", frames: 1000, level: 0.5f);
        var first = restart.Play(Request("a.wav", A)).Playback!;
        PullBoth(o, 400);

        var second = restart.Play(Request("a.wav", A)).Playback!;

        Assert.True(first.IsStopped);
        Assert.False(second.IsStopped);
        PullBoth(o, 10);
        Assert.True(first.IsFinished);
        Assert.Equal(1, restart.ActiveCount);
    }

    [Fact]
    public void Restart_never_plays_two_copies_together_on_either_output()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", frames: 1000, level: 0.5f);
        player.Play(Request("a.wav", A));
        PullBoth(outputs, 100);

        player.Play(Request("a.wav", A));

        // A sum of two copies would read 1.0. Only the new copy is heard, from its start, on both outputs.
        AssertAll(outputs.Speaker.Pull(1000), 0.5f);
        AssertAll(outputs.VirtualMic!.Pull(1000), 0.5f);
        AssertAll(outputs.Speaker.Pull(10), 0f);
        AssertAll(outputs.VirtualMic.Pull(10), 0f);
        Assert.Equal(0, player.ActiveCount);
    }

    [Fact]
    public void Restart_with_a_bad_file_keeps_the_old_copy_playing()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", frames: 1000, level: 0.5f);
        var first = player.Play(Request("a.wav", A)).Playback!;
        loader.AddDamaged("a.wav");

        var outcome = player.Play(Request("a.wav", A));

        Assert.Equal(PlayError.CannotDecode, outcome.Error);
        Assert.False(first.IsStopped);
        AssertAll(outputs.Speaker.Pull(10), 0.5f);
    }

    [Fact]
    public void Stop_rule_stops_the_clip_and_starts_nothing()
    {
        var (player, outputs, loader) = Create(PlayingClipRule.Stop);
        loader.AddClip("a.wav", frames: 1000, level: 0.5f);
        var first = player.Play(Request("a.wav", A)).Playback!;
        var opens = loader.Opens.Count;

        var outcome = player.Play(Request("a.wav", A));

        Assert.True(outcome.StoppedPlaying);
        Assert.False(outcome.Started);
        Assert.Equal(PlayError.None, outcome.Error);
        Assert.Null(outcome.Message);
        Assert.Equal(opens, loader.Opens.Count);
        Assert.True(first.IsStopped);
        AssertAll(outputs.Speaker.Pull(10), 0f);
        AssertAll(outputs.VirtualMic!.Pull(10), 0f);
    }

    [Fact]
    public void Stop_rule_plays_again_once_the_clip_has_stopped()
    {
        var (player, outputs, loader) = Create(PlayingClipRule.Stop);
        loader.AddClip("a.wav", frames: 1000, level: 0.5f);
        player.Play(Request("a.wav", A));
        player.Play(Request("a.wav", A));

        var third = player.Play(Request("a.wav", A));

        Assert.True(third.Started);
        Assert.False(third.StoppedPlaying);
        AssertAll(outputs.Speaker.Pull(10), 0.5f);
    }

    [Fact]
    public void Overlap_rule_plays_a_second_copy()
    {
        var (player, outputs, loader) = Create(PlayingClipRule.Overlap);
        loader.AddClip("a.wav", frames: 1000, level: 0.25f);
        var first = player.Play(Request("a.wav", A)).Playback!;

        var second = player.Play(Request("a.wav", A)).Playback!;

        Assert.False(first.IsStopped);
        Assert.Equal(2, player.ActiveCount);
        AssertAll(outputs.Speaker.Pull(10), 0.5f);
        AssertAll(outputs.VirtualMic!.Pull(10), 0.5f);
        Assert.NotSame(first, second);
    }

    // Owner decision 2026-12-15: a different clip stops the one playing, so clips never stack. This replaces the
    // earlier "different clips play together" behaviour, whatever the pressed-again rule is.
    [Theory]
    [InlineData(PlayingClipRule.Restart)]
    [InlineData(PlayingClipRule.Stop)]
    [InlineData(PlayingClipRule.Overlap)]
    public void Another_clip_stops_the_one_playing_on_both_outputs(PlayingClipRule rule)
    {
        var (player, outputs, loader) = Create(rule);
        loader.AddClip("a.wav", frames: 1000, level: 0.25f);
        loader.AddClip("b.wav", frames: 1000, level: 0.5f);
        var a = player.Play(Request("a.wav", A)).Playback!;
        PullBoth(outputs, 100);

        var b = player.Play(Request("b.wav", B));

        Assert.True(b.Started);
        Assert.True(a.IsStopped);
        // Only B is heard from the next buffer on: 0.75 would mean the clips stacked.
        AssertAll(outputs.Speaker.Pull(1000), 0.5f);
        AssertAll(outputs.VirtualMic!.Pull(1000), 0.5f);
        PullBoth(outputs, 10);
        Assert.True(a.IsFinished);
        Assert.Equal(0, player.ActiveCount);
    }

    [Fact]
    public void Another_clip_stops_every_copy_left_by_overlap()
    {
        var (player, _, loader) = Create(PlayingClipRule.Overlap);
        loader.AddClip("a.wav", frames: 1000, level: 0.25f);
        loader.AddClip("b.wav", frames: 1000, level: 0.25f);
        var first = player.Play(Request("a.wav", A)).Playback!;
        var second = player.Play(Request("a.wav", A)).Playback!;

        player.Play(Request("b.wav", B));

        Assert.True(first.IsStopped);
        Assert.True(second.IsStopped);
    }

    [Fact]
    public void A_bad_file_for_another_clip_stops_nothing()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", frames: 1000, level: 0.25f);
        loader.AddMissing("gone.wav");
        loader.AddDamaged("bad.wav");
        var a = player.Play(Request("a.wav", A)).Playback!;

        Assert.Equal(PlayError.FileMissing, player.Play(Request("gone.wav", B)).Error);
        Assert.Equal(PlayError.CannotDecode, player.Play(Request("bad.wav", Guid.NewGuid())).Error);

        Assert.False(a.IsStopped);
        AssertAll(outputs.Speaker.Pull(10), 0.25f);
    }

    [Fact]
    public void A_clip_does_not_stop_sounds_without_a_clip_id()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("chime.wav", frames: 1000, level: 0.25f);
        loader.AddClip("a.wav", frames: 1000, level: 0.25f);
        var chime = player.Play(new ClipRequest("chime.wav", "Chime")).Playback!;

        player.Play(Request("a.wav", A));

        Assert.False(chime.IsStopped);
        AssertAll(outputs.Speaker.Pull(10), 0.5f);
    }

    [Fact]
    public void A_sound_without_a_clip_id_does_not_stop_a_clip()
    {
        var (player, _, loader) = Create();
        loader.AddClip("a.wav", frames: 1000, level: 0.25f);
        loader.AddClip("chime.wav", frames: 1000, level: 0.25f);
        var a = player.Play(Request("a.wav", A)).Playback!;

        player.Play(new ClipRequest("chime.wav", "Chime"));

        Assert.False(a.IsStopped);
    }

    [Theory]
    [InlineData(PlayingClipRule.Restart)]
    [InlineData(PlayingClipRule.Stop)]
    public void Sounds_without_a_clip_id_are_never_restarted_or_stopped(PlayingClipRule rule)
    {
        var (player, _, loader) = Create(rule);
        loader.AddClip("chime.wav", frames: 1000, level: 0.25f);
        var first = player.Play(new ClipRequest("chime.wav", "Chime")).Playback!;

        var second = player.Play(new ClipRequest("chime.wav", "Chime"));

        Assert.True(second.Started);
        Assert.False(first.IsStopped);
        Assert.Equal(Guid.Empty, first.ClipId);
    }

    [Fact]
    public void Position_advances_with_reads_and_duration_is_known()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", frames: 48000, level: 0.5f);
        var playback = player.Play(Request("a.wav", A)).Playback!;

        Assert.Equal(A, playback.ClipId);
        Assert.Equal(TimeSpan.FromSeconds(1), playback.Duration);
        Assert.Equal(TimeSpan.Zero, playback.Position);

        outputs.Speaker.Pull(12000);

        Assert.Equal(TimeSpan.FromSeconds(0.25), playback.Position);
        Assert.Equal(0.25, playback.Progress, 6);
    }

    [Fact]
    public void Position_and_progress_go_back_to_zero_when_stopped_or_restarted()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", frames: 48000, level: 0.5f);
        var first = player.Play(Request("a.wav", A)).Playback!;
        outputs.Speaker.Pull(24000);
        Assert.True(first.Progress > 0);

        var second = player.Play(Request("a.wav", A)).Playback!;

        Assert.Equal(TimeSpan.Zero, first.Position);
        Assert.Equal(0d, first.Progress);
        Assert.Equal(0d, second.Progress);

        outputs.Speaker.Pull(4800);
        second.Stop();
        Assert.Equal(0d, second.Progress);
    }

    [Fact]
    public void Progress_is_0_when_the_duration_is_unknown_and_never_above_1()
    {
        var (player, outputs, loader) = Create();
        loader.AddClipWithoutDuration("a.wav", frames: 4800, level: 0.5f);
        var unknown = player.Play(Request("a.wav", A)).Playback!;
        outputs.Speaker.Pull(2400);
        Assert.Null(unknown.Duration);
        Assert.Equal(0d, unknown.Progress);

        // The decoder says 0.05 s, but the stream runs longer (an estimated MP3 length).
        var outputs2 = new FakeOutputs();
        var loader2 = new LongerThanItSaysLoader();
        using var player2 = new ClipPlayer(outputs2, loader2);
        player2.Start();
        var playback = player2.Play(Request("long.mp3", B)).Playback!;
        outputs2.Speaker.Pull(4800);

        Assert.Equal(1d, playback.Progress);
    }

    [Fact]
    public void Peak_level_reports_and_resets()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", frames: 1000, level: 0.5f);
        Assert.Equal(0f, player.TakeSpeakerPeak());

        player.Play(Request("a.wav", A));
        outputs.Speaker.Pull(100);
        outputs.VirtualMic!.Pull(100);

        Assert.Equal(0.5f, player.TakeSpeakerPeak(), Tolerance);
        Assert.Equal(0f, player.TakeSpeakerPeak());
        Assert.Equal(0.5f, player.TakeVirtualMicPeak(), Tolerance);
    }

    [Fact]
    public void Peak_level_follows_the_bus_volume()
    {
        var (player, outputs, loader) = Create();
        loader.AddClip("a.wav", frames: 1000, level: 0.8f);
        player.PersonalVolume = 0.5f;
        player.OthersVolume = 0.25f;

        player.Play(Request("a.wav", A));
        outputs.Speaker.Pull(100);
        outputs.VirtualMic!.Pull(100);

        Assert.Equal(0.4f, player.TakeSpeakerPeak(), Tolerance);
        Assert.Equal(0.2f, player.TakeVirtualMicPeak(), Tolerance);
    }

    [Fact]
    public void Without_a_virtual_mic_its_peak_is_zero()
    {
        var (player, _, _) = Create(virtualMicRate: null);

        Assert.Equal(0f, player.TakeVirtualMicPeak());
    }

    [Fact]
    public void Bus_resamples_to_a_44100_device()
    {
        var (player, outputs, loader) = Create(speakerRate: 44100);
        loader.AddClip("a.wav", frames: 48000, level: 0.5f);
        player.Play(Request("a.wav", A));

        // One second at 48 kHz becomes one second at 44.1 kHz: 44100 frames of the clip, then silence.
        var samples = new List<float>();
        for (var i = 0; i < 12; i++)
        {
            samples.AddRange(outputs.Speaker.Pull(4410));
        }

        var loud = samples.Count(s => Math.Abs(s) > 0.25f) / 2;
        Assert.InRange(loud, 44100 - 200, 44100 + 200);
        Assert.Equal(0.5f, samples[20000], 1e-3f);
        Assert.Equal(44100, outputs.Speaker.SampleRate);
    }

    [Fact]
    public void A_48000_device_gets_no_resampler()
    {
        var (_, outputs, _) = Create();

        Assert.Equal("PeakTap", outputs.Speaker.Source!.GetType().Name);
    }

    [Theory]
    [InlineData(48000)]
    [InlineData(44100)]
    public void Reading_a_bus_allocates_nothing_after_the_first_reads(int deviceRate)
    {
        var (player, outputs, loader) = Create(speakerRate: deviceRate);
        loader.AddClip("a.wav", frames: 48000 * 60, level: 0.5f);
        player.Play(Request("a.wav", A));
        var buffer = new float[480 * 2];

        // Warm up: the resampler and mixer size their buffers on the first reads.
        for (var i = 0; i < 20; i++)
        {
            outputs.Speaker.PullInto(buffer);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 500; i++)
        {
            outputs.Speaker.PullInto(buffer);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void Stop_clip_stops_only_that_clip()
    {
        var (player, outputs, loader) = Create(PlayingClipRule.Overlap);
        loader.AddClip("a.wav", frames: 1000, level: 0.5f);
        loader.AddClip("test.wav", frames: 1000, level: 0.25f);
        var a = player.Play(Request("a.wav", A)).Playback!;
        var chime = player.Play(new ClipRequest("test.wav", "Test")).Playback!;

        player.StopClip(A);

        Assert.True(a.IsStopped);
        Assert.False(chime.IsStopped);
        AssertAll(outputs.Speaker.Pull(10), 0.25f);
        AssertAll(outputs.VirtualMic!.Pull(10), 0.25f);
        Assert.Equal(1, player.ActiveCount);
    }

    /// <summary>A decoder whose length is shorter than what it really plays.</summary>
    private sealed class LongerThanItSaysLoader : IClipLoader
    {
        public IClipStream Open(string path, int sampleRate) =>
            new FakeClipStream(sampleRate, frames: 48000, level: 0.5f) { Duration = TimeSpan.FromSeconds(0.05) };
    }
}
