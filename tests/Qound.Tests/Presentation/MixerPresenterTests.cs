using Microsoft.Extensions.Time.Testing;
using Qound.Core.Audio;
using Qound.Core.Presentation;
using Qound.Core.Settings;
using Qound.Tests.Audio;

namespace Qound.Tests.Presentation;

public sealed class MixerPresenterTests : IDisposable
{
    private readonly string tempDir = Path.Combine(Path.GetTempPath(), "qound-mix-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider time = new();

    public void Dispose()
    {
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Slider_change_applies_at_once_and_saves_after_quiet_period()
    {
        using var settings = new SettingsStore(tempDir, time);
        using var messages = new MessageQueue(time);
        using var presenter = new MixerPresenter(settings, messages, time);
        var observedVolume = 100;
        settings.Changed += (_, e) => observedVolume = e.NewSettings.PersonalVolume;

        presenter.SetPersonalVolume(65);
        Assert.Equal(65, observedVolume);
        Assert.False(File.Exists(settings.FilePath));

        time.Advance(TimeSpan.FromMilliseconds(200));
        presenter.SetPersonalVolume(72);
        Assert.Equal(72, observedVolume);
        Assert.False(File.Exists(settings.FilePath));

        time.Advance(SettingsStore.DebounceDelay);
        Assert.True(File.Exists(settings.FilePath));

        using var reloaded = new SettingsStore(tempDir);
        reloaded.Load();
        Assert.Equal(72, reloaded.Current.PersonalVolume);
    }

    [Fact]
    public void Flush_writes_pending_slider_change_at_once()
    {
        using var settings = new SettingsStore(tempDir, time);
        using var messages = new MessageQueue(time);
        using var presenter = new MixerPresenter(settings, messages, time);

        presenter.SetOthersVolume(45);
        Assert.False(File.Exists(settings.FilePath));

        settings.Flush();
        Assert.True(File.Exists(settings.FilePath));

        using var reloaded = new SettingsStore(tempDir);
        reloaded.Load();
        Assert.Equal(45, reloaded.Current.OthersVolume);
    }

    [Fact]
    public void Meters_show_only_while_test_runs_and_stop_when_chime_ends()
    {
        using var settings = new SettingsStore(tempDir, time);
        using var messages = new MessageQueue(time);
        var outputs = new FakeOutputs();
        using var player = new ClipPlayer(outputs, new FakeLoader());
        player.Start();

        using var presenter = new MixerPresenter(
            settings,
            messages,
            time,
            () => player.PlayGenerated(() => new TestChime(), "Test"),
            player.TakeSpeakerPeak,
            player.TakeVirtualMicPeak,
            () => 0.5f);

        Assert.False(presenter.IsTesting);
        Assert.Equal(0, presenter.SampleMeters().Personal.LitCount);

        presenter.StartTest();
        Assert.True(presenter.IsTesting);

        outputs.Speaker.Pull(4800);
        outputs.VirtualMic!.Pull(4800);
        var reading = presenter.SampleMeters();
        Assert.True(reading.Personal.LitCount > 0);
        Assert.True(reading.Others.LitCount > 0);
        Assert.True(reading.Mic.LitCount > 0);

        for (var i = 0; i < 100; i++)
        {
            outputs.Speaker.Pull(1000);
            outputs.VirtualMic.Pull(1000);
        }

        Assert.False(presenter.IsTesting);
    }

    [Fact]
    public void Noise_cancellation_choice_updates_setting_and_ignores_unavailable_levels()
    {
        using var settings = new SettingsStore(tempDir, time);
        using var messages = new MessageQueue(time);
        using var presenter = new MixerPresenter(settings, messages, time);

        presenter.SetUnavailableNoiseLevels([NoiseCancellation.HighQuality]);
        Assert.False(presenter.IsNoiseLevelAvailable(NoiseCancellation.HighQuality));
        Assert.True(presenter.IsNoiseLevelAvailable(NoiseCancellation.Standard));

        presenter.SetNoiseCancellation(NoiseCancellation.HighQuality);
        Assert.Equal(NoiseCancellation.Standard, presenter.NoiseCancellation);

        presenter.SetNoiseCancellation(NoiseCancellation.Off);
        Assert.Equal(NoiseCancellation.Off, presenter.NoiseCancellation);
    }
}
