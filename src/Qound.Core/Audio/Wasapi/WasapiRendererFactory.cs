using System.Runtime.Versioning;
using NAudio.CoreAudioApi;
using Qound.Core.Devices;

namespace Qound.Core.Audio.Wasapi;

/// <summary>Opens a WASAPI <see cref="WasapiRenderer"/> for a specific Windows device id.</summary>
[SupportedOSPlatform("windows")]
public sealed class WasapiRendererFactory : IRendererFactory
{
    public IAudioRenderer Open(AudioDevice device)
    {
        using var enumerator = new MMDeviceEnumerator();
        return new WasapiRenderer(enumerator.GetDevice(device.Id));
    }
}
