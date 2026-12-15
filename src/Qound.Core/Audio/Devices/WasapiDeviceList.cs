using System.Runtime.Versioning;
using NAudio.CoreAudioApi;

namespace Qound.Core.Audio.Devices;

/// <summary>Reads the active playback devices from Windows. Opens no audio stream. Windows only.</summary>
[SupportedOSPlatform("windows")]
public sealed class WasapiDeviceList : IAudioDeviceList
{
    public IReadOnlyList<AudioDeviceInfo> PlaybackDevices()
    {
        using var enumerator = new MMDeviceEnumerator();
        var result = new List<AudioDeviceInfo>();
        foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            using (device)
            {
                result.Add(new AudioDeviceInfo(device.ID, device.FriendlyName));
            }
        }

        return result;
    }
}
