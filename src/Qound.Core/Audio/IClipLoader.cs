using NAudio.Wave;

namespace Qound.Core.Audio;

/// <summary>A decoded clip, streamed as 32-bit float stereo at the sample rate that was asked for.</summary>
public interface IClipStream : ISampleProvider, IDisposable
{
    /// <summary>How long the clip plays, or null when the decoder can't tell.</summary>
    TimeSpan? Duration => null;
}

/// <summary>Opens a sound file ready to be mixed.</summary>
public interface IClipLoader
{
    /// <summary>
    /// Opens <paramref name="path"/> and converts it to 32-bit float, stereo, at <paramref name="sampleRate"/>.
    /// Throws <see cref="FileNotFoundException"/> if the file is missing, and any other exception if it cannot be decoded.
    /// </summary>
    IClipStream Open(string path, int sampleRate);
}
