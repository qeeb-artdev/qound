using Qound.Core.Devices;
using Qound.Core.Presentation;
using Qound.Core.Settings;

namespace Qound.Tests.Devices;

public sealed class DeviceSelectionTests
{
    private static readonly AudioDevice DefaultSpeaker = new("sp-def", "Speakers (Realtek)", DeviceFlow.Output);
    private static readonly AudioDevice Headset = new("sp-usb", "USB Headset", DeviceFlow.Output);
    private static readonly AudioDevice CableIn = new("vb-in", VirtualMicFinder.VbCableExactName, DeviceFlow.Output, VirtualMicFinder.VbCableInterfaceName, "CABLE Input");
    private static readonly AudioDevice DefaultMic = new("mic-def", "Desktop Mic", DeviceFlow.Input);
    private static readonly AudioDevice UsbMic = new("mic-usb", "USB Mic", DeviceFlow.Input);
    private static readonly AudioDevice CableOut = new("vb-out", VirtualMicFinder.VbCableOutputExactName, DeviceFlow.Input, VirtualMicFinder.VbCableInterfaceName, "CABLE Output");

    private static DeviceCatalogSnapshot Catalog(bool withCable = true, bool withHeadset = true) =>
        new(
            Outputs: new[] { DefaultSpeaker }
                .Concat(withHeadset ? [Headset] : [])
                .Concat(withCable ? [CableIn] : [])
                .ToArray(),
            Inputs: new[] { DefaultMic, UsbMic }
                .Concat(withCable ? [CableOut] : [])
                .ToArray(),
            DefaultOutput: DefaultSpeaker,
            DefaultInput: DefaultMic);

    [Fact]
    public void Empty_id_uses_windows_default_and_auto_virtual_mic_and_hides_virtual_mic_from_speakers()
    {
        var resolved = DeviceSelection.Resolve(Catalog(), new QoundSettings());

        Assert.Equal(DefaultSpeaker, resolved.Speaker);
        Assert.Equal(DefaultMic, resolved.Mic);
        Assert.Equal(CableIn, resolved.VirtualMic);
        Assert.Equal("CABLE Output", resolved.VirtualMicOutputName);
        Assert.Equal(StatusCardState.Ready, resolved.StatusState);
        Assert.DoesNotContain(CableIn, resolved.SpeakerChoices);
    }

    [Fact]
    public void Saved_id_present_is_used()
    {
        var settings = new QoundSettings { SpeakerDeviceId = Headset.Id, MicDeviceId = UsbMic.Id };

        var resolved = DeviceSelection.Resolve(Catalog(), settings);

        Assert.Equal(Headset, resolved.Speaker);
        Assert.Equal(UsbMic, resolved.Mic);
        Assert.False(resolved.SpeakerFellBack);
        Assert.Null(resolved.SpeakerFallbackMessage);
    }

    [Fact]
    public void Saved_id_missing_falls_back_to_default_with_exact_spec_message()
    {
        var settings = new QoundSettings { SpeakerDeviceId = Headset.Id };
        var known = new Dictionary<string, string> { [Headset.Id] = Headset.Name };

        var resolved = DeviceSelection.Resolve(Catalog(withHeadset: false), settings, known);

        Assert.Equal(DefaultSpeaker, resolved.Speaker);
        Assert.True(resolved.SpeakerFellBack);
        Assert.Equal("USB Headset disconnected. Using Speakers (Realtek) for now.", resolved.SpeakerFallbackMessage);
    }

    [Fact]
    public void Virtual_mic_missing_gives_speaker_only_and_never_falls_back_to_default_speaker()
    {
        var noCable = DeviceSelection.Resolve(Catalog(withCable: false), new QoundSettings(), hadVirtualMicBefore: false);
        Assert.Null(noCable.VirtualMic);
        Assert.Equal(StatusCardState.NoVirtualMic, noCable.StatusState);

        var disappeared = DeviceSelection.Resolve(Catalog(withCable: false), new QoundSettings(), hadVirtualMicBefore: true);
        Assert.Null(disappeared.VirtualMic);
        Assert.Equal(DefaultSpeaker, disappeared.Speaker);
        Assert.Equal(StatusCardState.VirtualMicNotFound, disappeared.StatusState);
    }
}
