using Microsoft.Extensions.Time.Testing;
using Qound.Core.Hotkeys;
using Qound.Core.Presentation;
using Qound.Core.Settings;
using Qound.Core.Storage;

namespace Qound.Tests.Presentation;

public sealed class SettingsPresenterTests : IDisposable
{
    private readonly string tempDir = Path.Combine(Path.GetTempPath(), "qound-sp-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider time = new();

    public void Dispose()
    {
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Every_choice_has_its_exact_spec_label_and_high_quality_shows_delay_note()
    {
        using var settings = new SettingsStore(tempDir, time);
        using var messages = new MessageQueue(time);
        using var presenter = new SettingsPresenter(settings, messages);

        Assert.Equal("Restart it", SettingsPresenter.PlayingClipRuleLabel(PlayingClipRule.Restart));
        Assert.Equal("Stop it", SettingsPresenter.PlayingClipRuleLabel(PlayingClipRule.Stop));
        Assert.Equal("Play another copy on top", SettingsPresenter.PlayingClipRuleLabel(PlayingClipRule.Overlap));
        Assert.Equal("Stop all sounds", SettingsPresenter.ActionLabel(HotkeyAction.StopAll));
        Assert.Equal("Turn hotkeys off and on", SettingsPresenter.ActionLabel(HotkeyAction.ToggleHotkeys));
        Assert.Equal("Open Qound", SettingsPresenter.ActionLabel(HotkeyAction.OpenQound));
        Assert.Equal("Adds about 40 ms of delay to your voice.", presenter.HighQualityDelayNote);
    }

    [Fact]
    public void Toggle_saves_at_once_and_slider_saves_after_quiet_period()
    {
        using var settings = new SettingsStore(tempDir, time);
        using var messages = new MessageQueue(time);
        using var presenter = new SettingsPresenter(settings, messages);

        Assert.True(presenter.SetCloseToTray(false));
        Assert.True(File.Exists(settings.FilePath));

        presenter.SetNoiseStrength(55);
        Assert.Equal(55, presenter.NoiseStrength);

        using (var mid = new SettingsStore(tempDir))
        {
            mid.Load();
            Assert.Equal(70, mid.Current.NoiseStrength); // not flushed yet
        }

        time.Advance(SettingsStore.DebounceDelay);
        using (var after = new SettingsStore(tempDir))
        {
            after.Load();
            Assert.Equal(55, after.Current.NoiseStrength);
        }
    }

    [Fact]
    public void External_change_updates_the_page_and_failed_save_rolls_back()
    {
        using var settings = new SettingsStore(tempDir, time);
        using var messages = new MessageQueue(time);
        using var presenter = new SettingsPresenter(settings, messages);
        var raised = 0;
        presenter.Changed += (_, _) => raised++;

        // Simulate tray toggling hotkeys off
        settings.Update(s => s with { HotkeysOn = false });
        Assert.False(presenter.HotkeysOn);
        Assert.Equal(1, raised);

        // Lock settings directory by placing a file where temp path would conflict? Use a directory at FilePath!
        Directory.CreateDirectory(tempDir);
        File.Delete(settings.FilePath);
        Directory.CreateDirectory(settings.TempFilePath);

        Assert.False(presenter.SetStartWithWindows(false));
        Assert.True(presenter.StartWithWindows);
        Assert.Equal(StorageMessages.NotSaved, messages.Current?.Text);
    }
}
