namespace Qound.Core.Library;

/// <summary>The file work behind the library, behind an interface so tests can fake a full disk or a locked file.</summary>
public interface IClipFiles
{
    /// <summary>
    /// Copies <paramref name="source"/> to <paramref name="destination"/>, never opening the source for writing. Writes
    /// <c>&lt;destination&gt;.part</c> first and renames it, so a crash never leaves a half-copied clip. On any failure the
    /// part file is deleted. Throws <see cref="DiskFullException"/> when the disk is full and
    /// <see cref="OperationCanceledException"/> when cancelled.
    /// </summary>
    void Copy(string source, string destination, CancellationToken cancellationToken);

    /// <summary>Deletes the file if it exists. Throws if it exists and cannot be deleted.</summary>
    void Delete(string path);

    bool Exists(string path);
}

/// <summary>The disk filled up while copying a sound into the Sounds folder.</summary>
public sealed class DiskFullException : IOException
{
    public DiskFullException(string fileName, Exception? inner = null)
        : base($"Not enough space to copy {fileName}.", inner) => FileName = fileName;

    /// <summary>The name of the file that was being copied, without its folder.</summary>
    public string FileName { get; }
}
