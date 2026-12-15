using Microsoft.Extensions.Time.Testing;
using Qound.Core.Library;

namespace Qound.Tests.Library;

/// <summary>
/// A temp data folder (with Sounds inside), a source folder for the user's "original" files, a fake probe and files
/// that can fail on demand. Deleted afterwards; nothing touches the real %AppData%.
/// </summary>
public abstract class LibraryFixture : IDisposable
{
    protected LibraryFixture()
    {
        Directory.CreateDirectory(Source);
        Time.SetUtcNow(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));
    }

    protected string Root { get; } = Path.Combine(Path.GetTempPath(), "qound-cliplib-" + Guid.NewGuid().ToString("N"));

    protected string Data => Path.Combine(Root, "data");

    protected string Sounds => Path.Combine(Data, "Sounds");

    protected string Source => Path.Combine(Root, "source");

    protected FakeProbe Probe { get; } = new();

    protected FakeFiles Files { get; } = new();

    protected FakeTimeProvider Time { get; } = new();

    protected LibraryStore Store => new(Data);

    public void Dispose()
    {
        foreach (var file in Directory.Exists(Root) ? Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories) : [])
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }

    protected ClipLibrary NewLibrary() => new(Store, Probe, Files, Time);

    protected ClipLibrary LoadedLibrary()
    {
        var library = NewLibrary();
        library.Load();
        return library;
    }

    /// <summary>Writes a source file with a few bytes; the fake probe decides whether it "decodes".</summary>
    protected string SourceFile(string relative, byte fill = 7)
    {
        var path = Path.Combine(Source, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, [fill, fill, fill, fill]);
        return path;
    }

    protected static async Task<ImportResult> Import(ClipLibrary library, params string[] paths) =>
        await library.ImportAsync(paths);

    /// <summary>Makes every library.json save fail by putting a folder where the temp file must go.</summary>
    protected void BreakSaves() => Directory.CreateDirectory(Path.Combine(Data, LibraryStore.TempFileName));

    protected void FixSaves() => Directory.Delete(Path.Combine(Data, LibraryStore.TempFileName));

    protected string[] SoundFiles() =>
        Directory.Exists(Sounds) ? Directory.GetFiles(Sounds).Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal).ToArray() : [];
}

/// <summary>Decodes nothing: every file probes as 2 seconds unless told to fail or to give another length.</summary>
public sealed class FakeProbe : IClipProbe
{
    public static readonly Waveform Wave = Waveform.From([10, 200, 30]);

    public HashSet<string> Fails { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, TimeSpan> Durations { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Probed { get; } = [];

    public Action<string>? OnProbe { get; set; }

    public ProbeResult Probe(string path, CancellationToken cancellationToken)
    {
        lock (Probed)
        {
            Probed.Add(path);
        }

        OnProbe?.Invoke(path);
        cancellationToken.ThrowIfCancellationRequested();
        if (Fails.Contains(Path.GetFileName(path)))
        {
            throw new InvalidDataException("damaged");
        }

        return new ProbeResult(Durations.GetValueOrDefault(Path.GetFileName(path), TimeSpan.FromSeconds(2)), Wave);
    }
}

/// <summary>The real file system, plus a full disk, a failing copy or a locked delete on demand.</summary>
public sealed class FakeFiles : IClipFiles
{
    private readonly ClipFiles real = new();

    /// <summary>Source file names whose copy hits a full disk.</summary>
    public HashSet<string> DiskFullOn { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Source file names whose copy fails as locked.</summary>
    public HashSet<string> LockedSources { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>When true, every delete fails as if the file were in use.</summary>
    public bool DeletesFail { get; set; }

    public List<string> Deleted { get; } = [];

    public Action<string>? OnCopy { get; set; }

    public void Copy(string source, string destination, CancellationToken cancellationToken)
    {
        OnCopy?.Invoke(source);
        var name = Path.GetFileName(source);
        if (DiskFullOn.Contains(name))
        {
            throw new DiskFullException(name);
        }

        if (LockedSources.Contains(name))
        {
            throw new IOException("The file is in use.");
        }

        real.Copy(source, destination, cancellationToken);
    }

    public void Delete(string path)
    {
        if (DeletesFail)
        {
            throw new IOException("The file is in use.");
        }

        Deleted.Add(path);
        real.Delete(path);
    }

    public bool Exists(string path) => real.Exists(path);
}
