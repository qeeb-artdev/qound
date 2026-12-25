using Qound.Core.Devices;

namespace Qound.Tests.Devices;

public sealed class VirtualMicFinderTests
{
    private static AudioDevice Out(string id, string name, string iface = "", string desc = "") =>
        new(id, name, DeviceFlow.Output, iface, desc);

    private static AudioDevice In(string id, string name, string iface = "", string desc = "") =>
        new(id, name, DeviceFlow.Input, iface, desc);

    [Fact]
    public void Finds_vb_cable_input_by_exact_name_and_pairs_cable_output()
    {
        var cableIn = Out("out-vb", "CABLE Input (VB-Audio Virtual Cable)", "VB-Audio Virtual Cable", "CABLE Input");
        var cableOut = In("in-vb", "CABLE Output (VB-Audio Virtual Cable)", "VB-Audio Virtual Cable", "CABLE Output");

        var pair = VirtualMicFinder.Find([Out("out-sp", "Speakers"), cableIn], [cableOut]);

        Assert.NotNull(pair);
        Assert.Equal(VirtualCableKind.VbCable, pair.Kind);
        Assert.Equal(cableIn, pair.PlaybackDevice);
        Assert.Equal(cableOut, pair.RecordingDevice);
        Assert.Equal("CABLE Output", pair.OutputDisplayName);
    }

    [Fact]
    public void Ignores_cable_in_16ch_and_cable_a_and_b()
    {
        var outputs = new[]
        {
            Out("1", "CABLE In 16ch (VB-Audio Virtual Cable)", "VB-Audio Virtual Cable", "CABLE In 16ch"),
            Out("2", "CABLE-A Input (VB-Audio Cable A)", "VB-Audio Cable A", "CABLE-A Input"),
            Out("3", "CABLE-B Input (VB-Audio Cable B)", "VB-Audio Cable B", "CABLE-B Input"),
        };

        Assert.Null(VirtualMicFinder.Find(outputs, []));
    }

    [Fact]
    public void Finds_vb_cable_after_the_user_renamed_it()
    {
        var renamed = Out("out-vb", "My Soundboard Cable (VB-Audio Virtual Cable)", "VB-Audio Virtual Cable", "CABLE Input");
        var cableOut = In("in-vb", "CABLE Output (VB-Audio Virtual Cable)", "VB-Audio Virtual Cable", "CABLE Output");

        var pair = VirtualMicFinder.Find([renamed], [cableOut]);

        Assert.NotNull(pair);
        Assert.Equal(renamed, pair.PlaybackDevice);
        Assert.Equal("CABLE Output", pair.OutputDisplayName);
    }

    [Fact]
    public void Falls_back_to_voicemeeter_then_virtual_audio_cable()
    {
        var vmIn = Out("vm-in", "VoiceMeeter Input (VB-Audio VoiceMeeter VAIO)", "VB-Audio VoiceMeeter VAIO", "VoiceMeeter Input");
        var vmOut = In("vm-out", "VoiceMeeter Output (VB-Audio VoiceMeeter VAIO)", "VB-Audio VoiceMeeter VAIO", "VoiceMeeter Output");
        var vacIn = Out("vac-in", "Line 1 (Virtual Audio Cable)", "Virtual Audio Cable", "Line 1");
        var vacOut = In("vac-out", "Line 1 (Virtual Audio Cable)", "Virtual Audio Cable", "Line 1");

        var vmPair = VirtualMicFinder.Find([vacIn, vmIn], [vacOut, vmOut]);
        Assert.NotNull(vmPair);
        Assert.Equal(VirtualCableKind.VoiceMeeter, vmPair.Kind);
        Assert.Equal("VoiceMeeter Output", vmPair.OutputDisplayName);

        var vacPair = VirtualMicFinder.Find([vacIn], [vacOut]);
        Assert.NotNull(vacPair);
        Assert.Equal(VirtualCableKind.VirtualAudioCable, vacPair.Kind);
        Assert.Equal("Line 1 (Virtual Audio Cable)", vacPair.OutputDisplayName);
    }

    [Fact]
    public void Returns_none_when_no_cable_is_present()
    {
        var pair = VirtualMicFinder.Find([Out("sp", "Speakers (Realtek Audio)")], [In("mic", "Microphone (USB)")]);

        Assert.Null(pair);
    }
}
