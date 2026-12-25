using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Qound.App.Services;
using Qound.Core.Meters;
using Qound.Core.Presentation;
using Qound.Core.Settings;

namespace Qound.App.Mixer;

/// <summary>View model for the Mixer page (frames 15 and 17).</summary>
public sealed partial class MixerViewModel : ObservableObject
{
    private readonly MixerPresenter presenter;
    private readonly UiDispatcher ui;
    private readonly Action openDevicesDialog;
    private readonly PlaybackTicker ticker;

    [ObservableProperty]
    private MeterReading personalMeter = MeterReading.Silent;

    [ObservableProperty]
    private MeterReading othersMeter = MeterReading.Silent;

    [ObservableProperty]
    private MeterReading micMeter = MeterReading.Silent;

    public MixerViewModel(MixerPresenter presenter, UiDispatcher ui, Action openDevicesDialog)
    {
        this.presenter = presenter;
        this.ui = ui;
        this.openDevicesDialog = openDevicesDialog;
        ticker = ui.CreateTicker(OnMeterTick);
        this.presenter.Changed += (_, _) => ui.Post(Refresh);
        Refresh();
    }

    public string Title => "Mixer";

    public int PersonalVolume
    {
        get => presenter.PersonalVolume;
        set
        {
            if (presenter.PersonalVolume != value)
            {
                presenter.SetPersonalVolume(value);
                OnPropertyChanged();
            }
        }
    }

    public int OthersVolume
    {
        get => presenter.OthersVolume;
        set
        {
            if (presenter.OthersVolume != value)
            {
                presenter.SetOthersVolume(value);
                OnPropertyChanged();
            }
        }
    }

    public bool MicVoiceOn
    {
        get => presenter.MicVoiceOn;
        set
        {
            if (presenter.MicVoiceOn != value)
            {
                presenter.SetMicVoiceOn(value);
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsMicVolumeEnabled));
            }
        }
    }

    public bool IsMicAvailable => !presenter.MicAccessUnavailable;

    public bool IsMicVolumeEnabled => IsMicAvailable && MicVoiceOn;

    public int MicVoiceVolume
    {
        get => presenter.MicVoiceVolume;
        set
        {
            if (presenter.MicVoiceVolume != value)
            {
                presenter.SetMicVoiceVolume(value);
                OnPropertyChanged();
            }
        }
    }

    public bool IsNoiseOff => presenter.NoiseCancellation == NoiseCancellation.Off;

    public bool IsNoiseStandard => presenter.NoiseCancellation == NoiseCancellation.Standard;

    public bool IsNoiseHighQuality => presenter.NoiseCancellation == NoiseCancellation.HighQuality;

    public bool IsStandardAvailable => presenter.IsNoiseLevelAvailable(NoiseCancellation.Standard);

    public bool IsHighQualityAvailable => presenter.IsNoiseLevelAvailable(NoiseCancellation.HighQuality);

    public bool IsTesting => presenter.IsTesting;

    public bool ShowMicMeter => IsTesting && IsMicAvailable;

    public string TestButtonText => IsTesting ? "Stop test" : "Test";

    [RelayCommand]
    private void SelectNoiseOff() => presenter.SetNoiseCancellation(NoiseCancellation.Off);

    [RelayCommand]
    private void SelectNoiseStandard() => presenter.SetNoiseCancellation(NoiseCancellation.Standard);

    [RelayCommand]
    private void SelectNoiseHighQuality() => presenter.SetNoiseCancellation(NoiseCancellation.HighQuality);

    [RelayCommand]
    private void ChangeDevices() => openDevicesDialog();

    [RelayCommand]
    private void ToggleTest() => presenter.ToggleTest();

    private void Refresh()
    {
        OnPropertyChanged(nameof(PersonalVolume));
        OnPropertyChanged(nameof(OthersVolume));
        OnPropertyChanged(nameof(MicVoiceOn));
        OnPropertyChanged(nameof(IsMicAvailable));
        OnPropertyChanged(nameof(IsMicVolumeEnabled));
        OnPropertyChanged(nameof(MicVoiceVolume));
        OnPropertyChanged(nameof(IsNoiseOff));
        OnPropertyChanged(nameof(IsNoiseStandard));
        OnPropertyChanged(nameof(IsNoiseHighQuality));
        OnPropertyChanged(nameof(IsStandardAvailable));
        OnPropertyChanged(nameof(IsHighQualityAvailable));
        OnPropertyChanged(nameof(IsTesting));
        OnPropertyChanged(nameof(ShowMicMeter));
        OnPropertyChanged(nameof(TestButtonText));

        var testing = presenter.IsTesting;
        ticker.SetRunning(testing);
        if (!testing)
        {
            PersonalMeter = MeterReading.Silent;
            OthersMeter = MeterReading.Silent;
            MicMeter = MeterReading.Silent;
        }
    }

    private void OnMeterTick()
    {
        if (!presenter.IsTesting)
        {
            Refresh();
            return;
        }

        var snapshot = presenter.SampleMeters();
        PersonalMeter = snapshot.Personal;
        OthersMeter = snapshot.Others;
        MicMeter = snapshot.Mic;
    }
}
