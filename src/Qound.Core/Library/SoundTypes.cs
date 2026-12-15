namespace Qound.Core.Library;

/// <summary>The sound files Qound accepts: MP3, WAV, OGG and FLAC, in any letter case.</summary>
public static class SoundTypes
{
    public static IReadOnlyList<string> Extensions { get; } = [".mp3", ".wav", ".ogg", ".flac"];

    /// <summary>True when the path ends in a supported extension, for example "Airhorn.MP3".</summary>
    public static bool IsSupported(string path) =>
        Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
}
