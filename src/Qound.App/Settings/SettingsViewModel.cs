using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Qound.App.Services;
using Qound.Core.Devices;
using Qound.Core.Presentation;
using Qound.Core.Settings;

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
    private readonly UiDispatcher ui;
    private readonly Action openChangeDevices;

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
        UiDispatcher ui,
        Action openChangeDevices,
        string appVersion)
    {
        this.presenter = presenter;
        this.ui = ui;
        this.openChangeDevices = openChangeDevices;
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

    // Library (frame 24)
    public string SoundsFolder => presenter.SoundsFolder;

    // About (frame 25)
    public string AppVersion { get; }

    public string CreditsText { get; }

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
