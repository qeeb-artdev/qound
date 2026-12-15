namespace Qound.Core.Library;

/// <summary>The real file system.</summary>
public sealed class ClipFiles : IClipFiles
{
    /// <summary>Added to a copy's name while it is being written.</summary>
    public const string PartSuffix = ".part";

    private const int DiskFull = unchecked((int)0x80070070);
    private const int HandleDiskFull = unchecked((int)0x80070027);
    private const int BufferSize = 81920;

    public void Copy(string source, string destination, CancellationToken cancellationToken)
    {
        var part = destination + PartSuffix;
        try
        {
            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize))
            using (var output = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize))
            {
                var buffer = new byte[BufferSize];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, read);
                }

                output.Flush(flushToDisk: true);
            }

            File.Move(part, destination, overwrite: false);
        }
        catch (IOException ex) when (ex.HResult is DiskFull or HandleDiskFull)
        {
            TryDelete(part);
            throw new DiskFullException(Path.GetFileName(source), ex);
        }
        catch
        {
            TryDelete(part);
            throw;
        }
    }

    public void Delete(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    public bool Exists(string path) => File.Exists(path);

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover part file is removed the next time the library loads.
        }
    }
}
