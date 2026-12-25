using Qound.Core.Presentation;
using Qound.Core.Settings;

namespace Qound.Core.Devices;

/// <summary>The resolved devices Qound should actively use right now, plus any fallback notification.</summary>
public sealed record ResolvedDevices(
    AudioDevice? Speaker,
    AudioDevice? Mic,
    AudioDevice? VirtualMic,
    string VirtualMicOutputName,
    StatusCardState StatusState,
    bool SpeakerFellBack,
    bool MicFellBack,
    string? SpeakerFallbackMessage,
    string? MicFallbackMessage,
    IReadOnlyList<AudioDevice> SpeakerChoices);

/// <summary>
/// Pure device resolution: turns saved device ids (empty = Windows default / auto virtual mic) and the live catalog
/// into active Speaker, Mic, and Virtual Mic selections with Q5/Q6/Q7/Q37 rules.
/// </summary>
public static class DeviceSelection
{
    public static ResolvedDevices Resolve(
        DeviceCatalogSnapshot catalog,
        QoundSettings settings,
        IReadOnlyDictionary<string, string>? knownNames = null,
        bool hadVirtualMicBefore = false)
    {
        // 1. Resolve Virtual Mic (never falls back to Windows default, Q5).
        AudioDevice? virtualMic = null;
        string virtualMicOutputName = VirtualMicFinder.VbCableOutputShortName;
        var virtualMicMissing = false;

        if (!string.IsNullOrEmpty(settings.VirtualMicDeviceId))
        {
            virtualMic = catalog.Outputs.FirstOrDefault(d => d.Id == settings.VirtualMicDeviceId);
            if (virtualMic is not null)
            {
                virtualMicOutputName = VirtualMicFinder.OutputNameFor(virtualMic, catalog.Inputs);
            }
            else
            {
                virtualMicMissing = true;
            }
        }
        else
        {
            var detected = VirtualMicFinder.Find(catalog.Outputs, catalog.Inputs);
            if (detected is not null)
            {
                virtualMic = detected.PlaybackDevice;
                virtualMicOutputName = detected.OutputDisplayName;
            }
            else if (hadVirtualMicBefore)
            {
                virtualMicMissing = true;
            }
        }

        var statusState = virtualMic is not null
            ? StatusCardState.Ready
            : virtualMicMissing ? StatusCardState.VirtualMicNotFound : StatusCardState.NoVirtualMic;

        // 2. Speaker choices never include the chosen Virtual Mic (Q7).
        var speakerChoices = virtualMic is null
            ? catalog.Outputs
            : catalog.Outputs.Where(d => d.Id != virtualMic.Id).ToArray();

        AudioDevice? defaultSpeaker = catalog.DefaultOutput is { } defOut && (virtualMic is null || defOut.Id != virtualMic.Id)
            ? defOut
            : speakerChoices.FirstOrDefault();

        AudioDevice? speaker;
        var speakerFellBack = false;
        string? speakerFallbackMessage = null;

        if (string.IsNullOrEmpty(settings.SpeakerDeviceId))
        {
            speaker = defaultSpeaker;
        }
        else
        {
            speaker = speakerChoices.FirstOrDefault(d => d.Id == settings.SpeakerDeviceId);
            if (speaker is null)
            {
                speaker = defaultSpeaker;
                if (speaker is not null)
                {
                    speakerFellBack = true;
                    var missingName = KnownName(knownNames, settings.SpeakerDeviceId, "Speaker");
                    speakerFallbackMessage = DeviceMessages.Disconnected(missingName, speaker.Name);
                }
            }
        }

        // 3. Mic (empty = Windows default input).
        AudioDevice? mic;
        var micFellBack = false;
        string? micFallbackMessage = null;

        if (string.IsNullOrEmpty(settings.MicDeviceId))
        {
            mic = catalog.DefaultInput;
        }
        else
        {
            mic = catalog.Inputs.FirstOrDefault(d => d.Id == settings.MicDeviceId);
            if (mic is null)
            {
                mic = catalog.DefaultInput;
                if (mic is not null)
                {
                    micFellBack = true;
                    var missingName = KnownName(knownNames, settings.MicDeviceId, "Microphone");
                    micFallbackMessage = DeviceMessages.Disconnected(missingName, mic.Name);
                }
            }
        }

        return new ResolvedDevices(
            speaker,
            mic,
            virtualMic,
            virtualMicOutputName,
            statusState,
            speakerFellBack,
            micFellBack,
            speakerFallbackMessage,
            micFallbackMessage,
            speakerChoices);
    }

    private static string KnownName(IReadOnlyDictionary<string, string>? knownNames, string id, string fallback) =>
        knownNames is not null && knownNames.TryGetValue(id, out var name) && !string.IsNullOrWhiteSpace(name)
            ? name
            : fallback;
}
