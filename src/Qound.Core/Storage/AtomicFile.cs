using System.Text;

namespace Qound.Core.Storage;

/// <summary>
/// Writes a whole file so that a crash or a failed write never leaves it half-written: the text goes to
/// <c>&lt;name&gt;.tmp</c> in the same folder, is flushed to disk, and then replaces the real file.
/// </summary>
public static class AtomicFile
{
    /// <summary>Added to the file name to make the temp file's name, for example settings.json.tmp.</summary>
    public const string TempSuffix = ".tmp";

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>The temp file used while writing <paramref name="path"/>.</summary>
    public static string TempPathFor(string path) => path + TempSuffix;

    /// <summary>
    /// Writes <paramref name="text"/> as UTF-8 (no byte order mark) to <paramref name="path"/>, creating its folder if
    /// needed. If anything fails, the temp file is deleted, the old file is left as it was, and the error is thrown.
    /// </summary>
    public static void WriteAllText(string path, string text)
    {
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var tempPath = TempPathFor(fullPath);
        try
        {
            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(Utf8NoBom.GetBytes(text));
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(fullPath))
            {
                File.Replace(tempPath, fullPath, destinationBackupFileName: null);
            }
            else
            {
                File.Move(tempPath, fullPath);
            }
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
    }

    private static void TryDelete(string tempPath)
    {
        try
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The old file is still intact; a stale temp file is overwritten by the next write.
        }
    }
}
