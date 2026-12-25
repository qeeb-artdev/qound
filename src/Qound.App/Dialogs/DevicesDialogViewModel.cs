using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Qound.Core.Devices;
using Qound.Core.Settings;

namespace Qound.App.Dialogs;

public sealed record DeviceChoice(string Id, string Label)
{
    public override string ToString() => Label;
}

/// <summary>View model for the Change devices dialog (frame 16).</summary>
public sealed partial class DevicesDialogViewModel : ObservableObject
{
    private readonly DeviceCatalogSnapshot snapshot;
    private readonly string? autoVirtualMicId;
    private readonly Action<string, string, string> onSave;
    private readonly Action onClose;

    [ObservableProperty]
    private DeviceChoice? selectedSpeaker;

    [ObservableProperty]
    private DeviceChoice? selectedMic;

    [ObservableProperty]
    private DeviceChoice? selectedVirtualMic;

    public DevicesDialogViewModel(
        DeviceCatalogSnapshot snapshot,
        QoundSettings settings,
        Action<string, string, string> onSave,
        Action onClose)
    {
        this.snapshot = snapshot;
        this.onSave = onSave;
        this.onClose = onClose;

        var autoVirtual = VirtualMicFinder.Find(snapshot.Outputs, snapshot.Inputs)?.PlaybackDevice;
        autoVirtualMicId = autoVirtual?.Id;

        // Mic choices: Windows default at top, then real Windows input names.
        Mics.Add(new DeviceChoice("", DeviceMessages.WindowsDefault));
        foreach (var input in snapshot.Inputs)
        {
            Mics.Add(new DeviceChoice(input.Id, input.Name));
        }

        SelectedMic = Mics.FirstOrDefault(m => m.Id == settings.MicDeviceId) ?? Mics[0];

        // Virtual mic choices: all playback devices (with auto-detected VB-CABLE preselected when empty), plus None.
        if (snapshot.Outputs.Count == 0 || (autoVirtual is null && string.IsNullOrEmpty(settings.VirtualMicDeviceId)))
        {
            VirtualMics.Add(new DeviceChoice("", "None"));
        }

        foreach (var output in snapshot.Outputs)
        {
            VirtualMics.Add(new DeviceChoice(output.Id, output.Name));
        }

        var initialVirtualId = string.IsNullOrEmpty(settings.VirtualMicDeviceId)
            ? autoVirtualMicId ?? ""
            : settings.VirtualMicDeviceId;

        selectedVirtualMic = VirtualMics.FirstOrDefault(v => v.Id == initialVirtualId) ?? VirtualMics.FirstOrDefault();

        RebuildSpeakers(settings.SpeakerDeviceId);
    }

    public string Title => "Change devices";

    public ObservableCollection<DeviceChoice> Speakers { get; } = [];

    public ObservableCollection<DeviceChoice> Mics { get; } = [];

    public ObservableCollection<DeviceChoice> VirtualMics { get; } = [];

    partial void OnSelectedVirtualMicChanged(DeviceChoice? value) =>
        RebuildSpeakers(SelectedSpeaker?.Id ?? "");

    [RelayCommand]
    private void Save()
    {
        var speakerId = SelectedSpeaker?.Id ?? "";
        var micId = SelectedMic?.Id ?? "";
        var chosenVirtualId = SelectedVirtualMic?.Id ?? "";
        // Keep empty id when the user kept the auto-detected virtual mic so future renames/reconnects still auto-match.
        var virtualIdToSave = !string.IsNullOrEmpty(autoVirtualMicId) && chosenVirtualId == autoVirtualMicId
            ? ""
            : chosenVirtualId;

        onSave(speakerId, micId, virtualIdToSave);
        onClose();
    }

    [RelayCommand]
    private void Cancel() => onClose();

    private void RebuildSpeakers(string preferredSpeakerId)
    {
        var excludedVirtualId = SelectedVirtualMic?.Id;
        Speakers.Clear();
        Speakers.Add(new DeviceChoice("", DeviceMessages.WindowsDefault));

        // Q7: Never offer the chosen Virtual Mic in the Speaker list.
        foreach (var output in snapshot.Outputs)
        {
            if (!string.IsNullOrEmpty(excludedVirtualId) && output.Id == excludedVirtualId)
            {
                continue;
            }

            Speakers.Add(new DeviceChoice(output.Id, output.Name));
        }

        SelectedSpeaker = Speakers.FirstOrDefault(s => s.Id == preferredSpeakerId) ?? Speakers[0];
    }
}
