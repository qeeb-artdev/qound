using System.Runtime.Versioning;
using NAudio.CoreAudioApi;

namespace Qound.Core.Audio;

/// <summary>Finds the Windows default speaker and the VB-CABLE "CABLE Input" device. Windows only.</summary>
[SupportedOSPlatform("windows")]
public sealed class WasapiOutputFactory : IOutputFactory
{
    /// <summary>VB-CABLE's real device name. It is never renamed.</summary>
    public const string VirtualMicName = "CABLE Input";

    public IAudioRenderer OpenSpeaker()
    {
        using var enumerator = new MMDeviceEnumerator();
        return new WasapiRenderer(enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia));
    }

    public IAudioRenderer? OpenVirtualMic()
    {
        using var enumerator = new MMDeviceEnumerator();
        MMDevice? found = null;
        foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            if (found is null && device.FriendlyName.StartsWith(VirtualMicName, StringComparison.OrdinalIgnoreCase))
            {
                found = device;
            }
            else
            {
                device.Dispose();
            }
        }

        return found is null ? null : new WasapiRenderer(found);
    }
}
