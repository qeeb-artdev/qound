using NAudio.Wave;

namespace Qound.Core.Audio;

/// <summary>
/// The one format the engine mixes in: 32-bit float, stereo, 48 kHz. Clips are decoded to it, and each output resamples
/// once to its device's rate when that differs. Device swaps and noise cancellation then never see a second rate.
/// </summary>
public static class AudioFormat
{
    public const int EngineRate = 48000;

    public const int Channels = 2;

    public static WaveFormat Engine { get; } = WaveFormat.CreateIeeeFloatWaveFormat(EngineRate, Channels);
}
