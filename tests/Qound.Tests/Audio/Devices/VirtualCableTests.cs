using Qound.Core.Audio.Devices;

namespace Qound.Tests.Audio.Devices;

public sealed class VirtualCableTests
{
    /// <summary>A device list without Windows, like the one piece 6 will replace.</summary>
    private sealed class FakeDeviceList(params string[] names) : IAudioDeviceList
    {
        public IReadOnlyList<AudioDeviceInfo> PlaybackDevices() =>
            names.Select((name, i) => new AudioDeviceInfo("{0.0.0.00000000}." + i, name)).ToList();
    }

    [Fact]
    public void Finds_cable_input_among_other_vb_audio_devices()
    {
        var devices = new FakeDeviceList(
            "Speakers (Realtek(R) Audio)",
            "CABLE In 16ch (VB-Audio Virtual Cable)",
            "CABLE-A Input (VB-Audio Cable A)",
            "CABLE Input (VB-Audio Virtual Cable)",
            "CABLE-B Input (VB-Audio Cable B)");

        var found = VirtualCable.FindCableInput(devices.PlaybackDevices());

        Assert.Equal("CABLE Input (VB-Audio Virtual Cable)", found?.Name);
        Assert.Equal("{0.0.0.00000000}.3", found?.Id);
    }

    [Theory]
    [InlineData("CABLE In 16ch (VB-Audio Virtual Cable)")]
    [InlineData("CABLE-A Input (VB-Audio Cable A)")]
    [InlineData("CABLE Input")]
    [InlineData("CABLE Input (VB-Audio Virtual Cable) 2")]
    [InlineData("cable input (vb-audio virtual cable)")]
    [InlineData("Speakers (Realtek(R) Audio)")]
    public void Only_the_exact_name_matches(string name)
    {
        Assert.False(VirtualCable.IsCableInput(new AudioDeviceInfo("id", name)));
    }

    [Fact]
    public void No_cable_input_gives_null()
    {
        var devices = new FakeDeviceList("Speakers (Realtek(R) Audio)", "CABLE In 16ch (VB-Audio Virtual Cable)");

        Assert.Null(VirtualCable.FindCableInput(devices.PlaybackDevices()));
    }

    [Fact]
    public void Empty_list_gives_null()
    {
        Assert.Null(VirtualCable.FindCableInput(new FakeDeviceList().PlaybackDevices()));
    }
}
