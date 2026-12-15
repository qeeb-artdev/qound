namespace Qound.Core.Audio.Devices;

/// <summary>VB-CABLE's real device names and the rule for finding the one Qound sends clips to.</summary>
public static class VirtualCable
{
    /// <summary>The playback device Qound sends clips to, exactly as VB-CABLE's driver names it.</summary>
    public const string InputDeviceName = "CABLE Input (VB-Audio Virtual Cable)";

    /// <summary>The mic users pick in other apps, as shown on the status card.</summary>
    public const string OutputShortName = "CABLE Output";

    /// <summary>
    /// True only for VB-CABLE's own CABLE Input. Other VB-Audio devices such as "CABLE In 16ch" or "CABLE-A Input"
    /// never match.
    /// </summary>
    public static bool IsCableInput(AudioDeviceInfo device) =>
        string.Equals(device.Name, InputDeviceName, StringComparison.Ordinal);

    /// <summary>The first device that is CABLE Input, or null.</summary>
    public static AudioDeviceInfo? FindCableInput(IEnumerable<AudioDeviceInfo> devices) =>
        devices.FirstOrDefault(IsCableInput);
}
