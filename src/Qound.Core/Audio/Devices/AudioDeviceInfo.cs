namespace Qound.Core.Audio.Devices;

/// <summary>One Windows audio device as Windows names it, for example "CABLE Input (VB-Audio Virtual Cable)".</summary>
/// <param name="Id">The Windows device id.</param>
/// <param name="Name">The full name Windows shows, never renamed by Qound.</param>
public sealed record AudioDeviceInfo(string Id, string Name);

/// <summary>
/// Where the list of playback devices comes from. The app uses <see cref="WasapiDeviceList"/>; tests use a fake list.
/// Piece 6 replaces this with the full device catalog.
/// </summary>
public interface IAudioDeviceList
{
    /// <summary>The active playback (render) devices. Only reads the list; opens no audio.</summary>
    IReadOnlyList<AudioDeviceInfo> PlaybackDevices();
}
