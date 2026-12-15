using Qound.Core.Settings;

namespace Qound.Tests.Settings;

public class QoundSettingsTests
{
    [Fact]
    public void Defaults_match_the_behaviour_spec()
    {
        var s = new QoundSettings();

        Assert.Equal(100, s.PersonalVolume);
        Assert.Equal(100, s.OthersVolume);
        Assert.True(s.MicVoiceOn);
        Assert.Equal(100, s.MicVoiceVolume);
        Assert.Equal(NoiseCancellation.Standard, s.NoiseCancellation);
        Assert.Equal(70, s.NoiseStrength);
        Assert.Equal(PlayingClipRule.Restart, s.PlayingClipRule);
        Assert.True(s.HotkeysOn);
        Assert.Equal("Pause", s.StopAllKey);
        Assert.Equal("Scroll Lock", s.ToggleHotkeysKey);
        Assert.Equal("Ctrl+Alt+Q", s.OpenQoundKey);
        Assert.True(s.StartWithWindows);
        Assert.True(s.CloseToTray);
        Assert.False(s.FirstCloseDialogShown);
        Assert.True(s.CheckForUpdates);
        Assert.Equal("", s.SpeakerDeviceId);
        Assert.Equal("", s.MicDeviceId);
        Assert.Equal("", s.VirtualMicDeviceId);
        Assert.Equal(QoundSettings.CurrentVersion, s.Version);
    }

    [Fact]
    public void Setup_is_not_completed_by_default()
    {
        Assert.False(new QoundSettings().SetupCompleted);
    }

    [Fact]
    public void Setup_starts_at_step_zero_by_default()
    {
        Assert.Equal(0, new QoundSettings().SetupStep);
    }

    [Fact]
    public void Normalize_clamps_out_of_range_values()
    {
        var s = new QoundSettings
        {
            PersonalVolume = 150,
            OthersVolume = -5,
            MicVoiceVolume = 101,
            NoiseStrength = -1,
            SetupStep = -3,
            NoiseCancellation = (NoiseCancellation)99,
            PlayingClipRule = (PlayingClipRule)99,
            Version = 0,
        }.Normalize();

        Assert.Equal(100, s.PersonalVolume);
        Assert.Equal(0, s.OthersVolume);
        Assert.Equal(100, s.MicVoiceVolume);
        Assert.Equal(0, s.NoiseStrength);
        Assert.Equal(0, s.SetupStep);
        Assert.Equal(NoiseCancellation.Standard, s.NoiseCancellation);
        Assert.Equal(PlayingClipRule.Restart, s.PlayingClipRule);
        Assert.Equal(QoundSettings.CurrentVersion, s.Version);
    }

    [Fact]
    public void Normalize_leaves_good_settings_unchanged()
    {
        var s = new QoundSettings { PersonalVolume = 40, SetupStep = 2, NoiseCancellation = NoiseCancellation.Off };

        Assert.Equal(s, s.Normalize());
    }
}
