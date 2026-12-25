namespace Qound.Core.Devices;

public enum DeviceFlow
{
    Output,
    Input,
}

/// <summary>
/// A Windows audio device using its real Windows friendly name (never renamed by Qound, CLAUDE rule 3).
/// </summary>
/// <param name="Id">The Windows MMDevice endpoint id.</param>
/// <param name="Name">The Windows friendly name, e.g. "CABLE Input (VB-Audio Virtual Cable)".</param>
/// <param name="Flow">Playback (Output) or Recording (Input).</param>
/// <param name="InterfaceName">The hardware/driver interface name (PKEY_DeviceInterface_FriendlyName), e.g. "VB-Audio Virtual Cable".</param>
/// <param name="Description">The endpoint description (PKEY_Device_DeviceDesc), e.g. "CABLE Input".</param>
public sealed record AudioDevice(
    string Id,
    string Name,
    DeviceFlow Flow,
    string InterfaceName = "",
    string Description = "");
