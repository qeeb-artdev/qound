using NAudio.CoreAudioApi;
using System.Runtime.Versioning;
using NAudio.Wave;

namespace Qound.Core.Audio;

/// <summary>One WASAPI output device in shared mode. Opened once and kept open.</summary>
[SupportedOSPlatform("windows")]
public sealed class WasapiRenderer : IAudioRenderer
{
    private readonly MMDevice device;
    private WasapiPlayer? player;
    private volatile bool disposed;

    public WasapiRenderer(MMDevice device)
    {
        this.device = device;
        using var client = device.CreateAudioClient();
        SampleRate = client.MixFormat.SampleRate;
    }

    public event EventHandler? Invalidated;

    /// <summary>The device's own name, for example "CABLE Input (VB-Audio Virtual Cable)".</summary>
    public string DeviceName => device.FriendlyName;

    public int SampleRate { get; }

    public void Start(ISampleProvider source)
    {
        // Event-driven shared mode with a small buffer keeps the delay between a press and the sound short.
        player = new WasapiPlayerBuilder()
            .WithDevice(device)
            .WithSharedMode()
            .WithEventSync()
            .WithLatency(50)
            .Build();
        player.PlaybackStopped += OnPlaybackStopped;
        player.Init(source.ToWaveProvider());
        player.Play();
    }

    public void Dispose()
    {
        disposed = true;
        if (player is not null)
        {
            player.PlaybackStopped -= OnPlaybackStopped;
            player.Dispose();
            player = null;
        }

        device.Dispose();
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        // A mixer with ReadFully = true never ends naturally, so any stop while not disposed indicates invalidation
        // (AUDCLNT_E_DEVICE_INVALIDATED on format change, sleep/resume, Bluetooth switch, or disconnect).
        if (!disposed)
        {
            Invalidated?.Invoke(this, EventArgs.Empty);
        }
    }
}
