using Qound.Core.Devices;

namespace Qound.Tests.Devices;

public sealed class DeviceMessagesTests
{
    [Fact]
    public void Exact_device_messages_match_behaviour_spec()
    {
        Assert.Equal("USB Headset disconnected. Using Speakers for now.", DeviceMessages.Disconnected("USB Headset", "Speakers"));
        Assert.Equal("Virtual mic not found", DeviceMessages.VirtualMicNotFound);
        Assert.Equal("No virtual mic", DeviceMessages.NoVirtualMic);
        Assert.Equal("Windows default", DeviceMessages.WindowsDefault);
    }
}
