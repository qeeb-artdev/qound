namespace Qound.Core.Devices;

/// <summary>Exact device wording from the behaviour spec and Q37.</summary>
public static class DeviceMessages
{
    public const string WindowsDefault = "Windows default";
    public const string NoVirtualMic = "No virtual mic";
    public const string VirtualMicNotFound = "Virtual mic not found";

    /// <summary>"&lt;device&gt; disconnected. Using &lt;default&gt; for now."</summary>
    public static string Disconnected(string deviceName, string defaultName) =>
        $"{deviceName} disconnected. Using {defaultName} for now.";
}
