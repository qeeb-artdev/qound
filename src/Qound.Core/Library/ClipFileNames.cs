namespace Qound.Core.Library;

/// <summary>Rules for the file names of Qound's copies in the Sounds folder.</summary>
public static class ClipFileNames
{
    // Windows' invalid file name characters, checked on every OS so the rules are the same in tests.
    private const string InvalidCharacters = "<>:\"/\\|?*";

    private static readonly string[] DeviceNames =
    [
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    ];

    /// <summary>
    /// True when <paramref name="fileName"/> is a plain file name that can only mean a file directly inside the Sounds
    /// folder: no folder part (\, /, ..), no drive letter or stream (:), no invalid characters, no name Windows treats
    /// as a device, and no trailing dot or space (Windows drops those, which could turn "..." into "..").
    /// </summary>
    public static bool IsPlain(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || fileName is "." or "..")
        {
            return false;
        }

        foreach (var c in fileName)
        {
            if (c < ' ' || InvalidCharacters.Contains(c))
            {
                return false;
            }
        }

        if (fileName[0] == ' ' || fileName[^1] is '.' or ' ')
        {
            return false;
        }

        var stem = fileName.Split('.')[0].TrimEnd();
        return !DeviceNames.Contains(stem, StringComparer.OrdinalIgnoreCase);
    }
}
