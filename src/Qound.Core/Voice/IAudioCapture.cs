using Qound.Core.Devices;

namespace Qound.Core.Voice;

/// <summary>Callback invoked on the capture thread with interleaved float samples and a QPC timestamp.</summary>
public delegate void AudioCaptureHandler(ReadOnlySpan<float> samples, long qpcTimestamp);

/// <summary>Microphone capture stream. Live implementation uses WASAPI shared event-driven capture.</summary>
public interface IAudioCapture : IDisposable
{
    event EventHandler? Invalidated;

    int SampleRate { get; }

    int Channels { get; }

    void Start(AudioCaptureHandler onSamples);

    void Stop();
}

/// <summary>Opens an <see cref="IAudioCapture"/> for a specific Windows recording device.</summary>
public interface ICaptureFactory
{
    IAudioCapture Open(AudioDevice device);
}

/// <summary>Exact microphone wording from the behaviour spec and Q38.</summary>
public static class VoiceMessages
{
    public const string MicAccessDenied = "Mic cannot be accessed. Turn on microphone access in Windows settings.";
}
