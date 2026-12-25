using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Qound.App.Services;
using Qound.Core.Devices;
using Qound.Core.Hotkeys;
using Qound.Core.Presentation;
using Qound.Core.Settings;
using Qound.Core.Voice;

namespace Qound.App.Settings;

public enum SettingsSectionKind
{
    General,
    Audio,
    Mic,
    Hotkeys,
    Library,
    About,
}

public sealed record SettingsSectionItem(SettingsSectionKind Kind, string Title);

/// <summary>View model for the Settings page (frames 20 to 25).</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsPresenter presenter;
    private readonly NoiseTest? noiseTest;
    private readonly UiDispatcher ui;
    private readonly Action openChangeDevices;
    private readonly Action<HotkeyAction> openGlobalHotkeyDialog;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGeneral))]
    [NotifyPropertyChangedFor(nameof(IsAudio))]
    [NotifyPropertyChangedFor(nameof(IsMic))]
    [NotifyPropertyChangedFor(nameof(IsHotkeys))]
    [NotifyPropertyChangedFor(nameof(IsLibrary))]
    [NotifyPropertyChangedFor(nameof(IsAbout))]
    private SettingsSectionItem selectedSection;

    [ObservableProperty]
    private string speakerName = DeviceMessages.WindowsDefault;

    [ObservableProperty]
    private string micName = DeviceMessages.WindowsDefault;

    [ObservableProperty]
    private string virtualMicName = DeviceMessages.NoVirtualMic;

    public SettingsViewModel(
        SettingsPresenter presenter,
        NoiseTest? noiseTest,
        UiDispatcher ui,
        Action openChangeDevices,
        Action<HotkeyAction> openGlobalHotkeyDialog,
        string appVersion)
    {
        this.presenter = presenter;
        this.noiseTest = noiseTest;
        this.ui = ui;
        this.openChangeDevices = openChangeDevices;
        this.openGlobalHotkeyDialog = openGlobalHotkeyDialog;
        AppVersion = appVersion;
        CreditsText = LoadEmbeddedCredits();

        Sections =
        [
            new(SettingsSectionKind.General, "General"),
            new(SettingsSectionKind.Audio, "Audio"),
            new(SettingsSectionKind.Mic, "Mic"),
            new(SettingsSectionKind.Hotkeys, "Hotkeys"),
            new(SettingsSectionKind.Library, "Library"),
            new(SettingsSectionKind.About, "About"),
        ];
        selectedSection = Sections[0];

        this.presenter.Changed += (_, _) => ui.Post(Refresh);
        if (this.noiseTest is not null)
        {
            this.noiseTest.PhaseChanged += (_, _) => ui.Post(RefreshNoiseTest);
        }
    }

    public string Title => "Settings";

    public ObservableCollection<SettingsSectionItem> Sections { get; }

    public bool IsGeneral => SelectedSection.Kind == SettingsSectionKind.General;

    public bool IsAudio => SelectedSection.Kind == SettingsSectionKind.Audio;

    public bool IsMic => SelectedSection.Kind == SettingsSectionKind.Mic;

    public bool IsHotkeys => SelectedSection.Kind == SettingsSectionKind.Hotkeys;

    public bool IsLibrary => SelectedSection.Kind == SettingsSectionKind.Library;

    public bool IsAbout => SelectedSection.Kind == SettingsSectionKind.About;

    // General (frame 20)
    public bool StartWithWindows
    {
        get => presenter.StartWithWindows;
        set
        {
            if (presenter.StartWithWindows != value)
            {
                presenter.SetStartWithWindows(value);
                OnPropertyChanged();
            }
        }
    }

    public bool CloseToTray
    {
        get => presenter.CloseToTray;
        set
        {
            if (presenter.CloseToTray != value)
            {
                presenter.SetCloseToTray(value);
                OnPropertyChanged();
            }
        }
    }

    public bool CheckForUpdates
    {
        get => presenter.CheckForUpdates;
        set
        {
            if (presenter.CheckForUpdates != value)
            {
                presenter.SetCheckForUpdates(value);
                OnPropertyChanged();
            }
        }
    }

    // Audio (frame 21)
    public bool IsRuleRestart => presenter.PlayingClipRule == PlayingClipRule.Restart;

    public bool IsRuleStop => presenter.PlayingClipRule == PlayingClipRule.Stop;

    public bool IsRuleOverlap => presenter.PlayingClipRule == PlayingClipRule.Overlap;

    public string RestartLabel => SettingsPresenter.PlayingClipRuleLabel(PlayingClipRule.Restart);

    public string StopLabel => SettingsPresenter.PlayingClipRuleLabel(PlayingClipRule.Stop);

    public string OverlapLabel => SettingsPresenter.PlayingClipRuleLabel(PlayingClipRule.Overlap);

    // Mic (frame 22)
    public bool IsNoiseOff => presenter.NoiseCancellation == NoiseCancellation.Off;

    public bool IsNoiseStandard => presenter.NoiseCancellation == NoiseCancellation.Standard;

    public bool IsNoiseHighQuality => presenter.NoiseCancellation == NoiseCancellation.HighQuality;

    public bool IsStandardAvailable => presenter.IsNoiseLevelAvailable(NoiseCancellation.Standard);

    public bool IsHighQualityAvailable => presenter.IsNoiseLevelAvailable(NoiseCancellation.HighQuality);

    public string HighQualityDelayNote => presenter.HighQualityDelayNote;

    public bool IsStrengthEnabled => !IsNoiseOff;

    public int NoiseStrength
    {
        get => presenter.NoiseStrength;
        set
        {
            if (presenter.NoiseStrength != value)
            {
                presenter.SetNoiseStrength(value);
                OnPropertyChanged();
            }
        }
    }

    public bool CanRunNoiseTest => noiseTest is not null && !presenter.MicAccessUnavailable;

    public string NoiseTestButtonText => (noiseTest?.Phase ?? NoiseTestPhase.Idle) switch
    {
        NoiseTestPhase.Recording => "Recording 5 s... (cancel)",
        NoiseTestPhase.Playing => "Playing back... (cancel)",
        _ => "Record 5 s and listen",
    };

    public string NoiseTestHint => (noiseTest?.Phase ?? NoiseTestPhase.Idle) switch
    {
        NoiseTestPhase.Recording => "Speak normally for 5 seconds. Audio stays in memory only.",
        NoiseTestPhase.Playing => "Playing back on your Speaker only with your chosen setting.",
        _ => "Records 5 seconds in memory and plays it back on your Speaker only.",
    };

    // Hotkeys (frame 23)
    public bool HotkeysOn
    {
        get => presenter.HotkeysOn;
        set
        {
            if (presenter.HotkeysOn != value)
            {
                presenter.SetHotkeysOn(value);
                OnPropertyChanged();
            }
        }
    }

    public string StopAllLabel => SettingsPresenter.ActionLabel(HotkeyAction.StopAll);

    public string ToggleHotkeysLabel => SettingsPresenter.ActionLabel(HotkeyAction.ToggleHotkeys);

    public string OpenQoundLabel => SettingsPresenter.ActionLabel(HotkeyAction.OpenQound);

    public string StopAllKeyDisplay => string.IsNullOrWhiteSpace(presenter.StopAllKey) ? "Not set" : presenter.StopAllKey;

    public string ToggleHotkeysKeyDisplay => string.IsNullOrWhiteSpace(presenter.ToggleHotkeysKey) ? "Not set" : presenter.ToggleHotkeysKey;

    public string OpenQoundKeyDisplay => string.IsNullOrWhiteSpace(presenter.OpenQoundKey) ? "Not set" : presenter.OpenQoundKey;

    // Library (frame 24)
    public string SoundsFolder => presenter.SoundsFolder;

    // About (frame 25)
    public string AppVersion { get; }

    public string CreditsText { get; }

    partial void OnSelectedSectionChanged(SettingsSectionItem value)
    {
        if (value.Kind != SettingsSectionKind.Mic)
        {
            noiseTest?.Cancel();
        }
    }

    public void UpdateDevices(ResolvedDevices resolved) => ui.Post(() =>
    {
        SpeakerName = resolved.Speaker?.Name ?? "No speaker found";
        MicName = resolved.Mic?.Name ?? "No microphone found";
        VirtualMicName = resolved.VirtualMic?.Name ?? DeviceMessages.NoVirtualMic;
    });

    [RelayCommand]
    private void ChangeDevices() => openChangeDevices();

    [RelayCommand]
    private void SelectRuleRestart() => presenter.SetPlayingClipRule(PlayingClipRule.Restart);

    [RelayCommand]
    private void SelectRuleStop() => presenter.SetPlayingClipRule(PlayingClipRule.Stop);

    [RelayCommand]
    private void SelectRuleOverlap() => presenter.SetPlayingClipRule(PlayingClipRule.Overlap);

    [RelayCommand]
    private void SelectNoiseOff() => presenter.SetNoiseCancellation(NoiseCancellation.Off);

    [RelayCommand]
    private void SelectNoiseStandard() => presenter.SetNoiseCancellation(NoiseCancellation.Standard);

    [RelayCommand]
    private void SelectNoiseHighQuality() => presenter.SetNoiseCancellation(NoiseCancellation.HighQuality);

    [RelayCommand]
    private void ToggleNoiseTest()
    {
        if (noiseTest is null || !CanRunNoiseTest)
        {
            return;
        }

        if (noiseTest.Phase != NoiseTestPhase.Idle)
        {
            noiseTest.Cancel();
        }
        else
        {
            noiseTest.Start(presenter.NoiseCancellation, presenter.NoiseStrength);
        }
    }

    [RelayCommand]
    private void EditStopAllKey() => openGlobalHotkeyDialog(HotkeyAction.StopAll);

    [RelayCommand]
    private void EditToggleHotkeysKey() => openGlobalHotkeyDialog(HotkeyAction.ToggleHotkeys);

    [RelayCommand]
    private void EditOpenQoundKey() => openGlobalHotkeyDialog(HotkeyAction.OpenQound);

    [RelayCommand]
    private void OpenSoundsFolder()
    {
        Directory.CreateDirectory(SoundsFolder);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{SoundsFolder}\"") { UseShellExecute = true });
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(StartWithWindows));
        OnPropertyChanged(nameof(CloseToTray));
        OnPropertyChanged(nameof(CheckForUpdates));
        OnPropertyChanged(nameof(IsRuleRestart));
        OnPropertyChanged(nameof(IsRuleStop));
        OnPropertyChanged(nameof(IsRuleOverlap));
        OnPropertyChanged(nameof(IsNoiseOff));
        OnPropertyChanged(nameof(IsNoiseStandard));
        OnPropertyChanged(nameof(IsNoiseHighQuality));
        OnPropertyChanged(nameof(IsStandardAvailable));
        OnPropertyChanged(nameof(IsHighQualityAvailable));
        OnPropertyChanged(nameof(IsStrengthEnabled));
        OnPropertyChanged(nameof(NoiseStrength));
        OnPropertyChanged(nameof(CanRunNoiseTest));
        OnPropertyChanged(nameof(HotkeysOn));
        OnPropertyChanged(nameof(StopAllKeyDisplay));
        OnPropertyChanged(nameof(ToggleHotkeysKeyDisplay));
        OnPropertyChanged(nameof(OpenQoundKeyDisplay));
    }

    private void RefreshNoiseTest()
    {
        OnPropertyChanged(nameof(NoiseTestButtonText));
        OnPropertyChanged(nameof(NoiseTestHint));
    }

    private static string LoadEmbeddedCredits()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream("Qound.App.CREDITS.md");
        if (stream is null)
        {
            return "Qound is free and open source under the MIT licence.";
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
