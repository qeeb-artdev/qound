using Qound.Core.Devices;

namespace Qound.Core.Audio;

/// <summary>Opens an <see cref="IAudioRenderer"/> for a specific <see cref="AudioDevice"/>.</summary>
public interface IRendererFactory
{
    IAudioRenderer Open(AudioDevice device);
}
