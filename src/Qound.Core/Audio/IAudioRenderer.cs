using NAudio.Wave;

namespace Qound.Core.Audio;

/// <summary>
/// One open audio device that keeps pulling samples from a source until it is disposed.
/// The real one wraps a WASAPI device; tests use a fake that needs no hardware.
/// </summary>
public interface IAudioRenderer : IDisposable
{
    /// <summary>Raised when the underlying output stream is invalidated (device unplugged, format changed, sleep/resume).</summary>
    event EventHandler? Invalidated;

    /// <summary>The sample rate the device runs at. Everything sent to it must use this rate.</summary>
    int SampleRate { get; }

    /// <summary>Starts the device. <paramref name="source"/> must be 32-bit float, stereo, at <see cref="SampleRate"/>.</summary>
    void Start(ISampleProvider source);
}
