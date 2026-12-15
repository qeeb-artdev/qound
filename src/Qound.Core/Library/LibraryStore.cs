using System.Text.Json;
using Qound.Core.Storage;

namespace Qound.Core.Library;

/// <summary>
/// Reads and writes library.json in one folder, next to the Sounds folder. Writes are atomic. A damaged file is kept as
/// library.bad.json and the list is rebuilt from the sound files in Sounds. The store holds no list of its own.
/// </summary>
public sealed class LibraryStore
{
    public const string FileName = "library.json";
    public const string BadFileName = "library.bad.json";
    public const string TempFileName = FileName + AtomicFile.TempSuffix;

    private readonly object gate = new();

    /// <param name="folder">The data folder that holds library.json and the Sounds folder.</param>
    public LibraryStore(string folder)
    {
        Folder = folder;
        FilePath = Path.Combine(folder, FileName);
        BadFilePath = Path.Combine(folder, BadFileName);
        SoundsFolder = Path.Combine(folder, AppPaths.SoundsFolderName);
    }

    /// <summary>A store for the real %AppData%\Qound folder.</summary>
    public static LibraryStore CreateDefault() => new(AppPaths.DataFolder);

    public string Folder { get; }

    public string FilePath { get; }

    public string BadFilePath { get; }

    public string SoundsFolder { get; }

    /// <summary>
    /// Loads library.json. A missing file gives an empty library. Missing fields get their defaults, volumes are kept
    /// between 0 and 150%, and an entry whose file name is not a plain name inside Sounds is dropped. A damaged file is
    /// renamed to library.bad.json, the list is rebuilt from the files in Sounds and saved at once, and the result
    /// carries the message to show.
    /// </summary>
    public LibraryLoadResult Load()
    {
        lock (gate)
        {
            if (!File.Exists(FilePath))
            {
                return new LibraryLoadResult([], null);
            }

            var json = File.ReadAllText(FilePath);
            LibraryFile? file;
            try
            {
                file = JsonSerializer.Deserialize<LibraryFile>(json, QoundJson.Options);
            }
            catch (JsonException)
            {
                file = null;
            }

            if (file is null)
            {
                return Rebuild();
            }

            return new LibraryLoadResult(Clean(file.Clips ?? []), null);
        }
    }

    /// <summary>Writes the clips, in this order, to library.json atomically. Throws if the write fails.</summary>
    public void Save(IEnumerable<Clip> clips)
    {
        lock (gate)
        {
            Write(clips.ToList());
        }
    }

    private void Write(IReadOnlyList<Clip> clips)
    {
        var file = new LibraryFile { Clips = clips };
        AtomicFile.WriteAllText(FilePath, JsonSerializer.Serialize(file, QoundJson.Options));
    }

    private LibraryLoadResult Rebuild()
    {
        KeepBadFile();
        var clips = ClipsFromSoundsFolder();
        try
        {
            Write(clips);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The rebuilt list is still used now; the next change to the library tries to save it again.
        }

        return new LibraryLoadResult(clips, LibraryMessages.Rebuilt);
    }

    /// <summary>
    /// One clip per sound file in Sounds, sorted by file name ignoring case, so the order is the same every time.
    /// Name from the file name, no hotkey, volume 100%, duration and waveform unknown.
    /// </summary>
    private List<Clip> ClipsFromSoundsFolder()
    {
        if (!Directory.Exists(SoundsFolder))
        {
            return [];
        }

        return Directory.EnumerateFiles(SoundsFolder)
            .Select(Path.GetFileName)
            .OfType<string>()
            .Where(name => SoundTypes.IsSupported(name) && ClipFileNames.IsPlain(name))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ThenBy(name => name, StringComparer.Ordinal)
            .Select(name => new Clip
            {
                Id = Guid.NewGuid(),
                Name = Path.GetFileNameWithoutExtension(name),
                FileName = name,
                AddedAt = new DateTimeOffset(File.GetCreationTimeUtc(Path.Combine(SoundsFolder, name)), TimeSpan.Zero),
            })
            .ToList();
    }

    /// <summary>Drops unsafe entries and fills in or fixes everything else.</summary>
    private static List<Clip> Clean(IEnumerable<Clip?> clips)
    {
        var ids = new HashSet<Guid>();
        var result = new List<Clip>();
        foreach (var clip in clips)
        {
            // Remove deletes Qound's copy by this name, so it must never point outside the Sounds folder.
            if (clip is null || !ClipFileNames.IsPlain(clip.FileName))
            {
                continue;
            }

            var id = clip.Id == Guid.Empty || !ids.Add(clip.Id) ? Guid.NewGuid() : clip.Id;
            ids.Add(id);
            result.Add(clip with
            {
                Id = id,
                Name = string.IsNullOrWhiteSpace(clip.Name) ? Path.GetFileNameWithoutExtension(clip.FileName) : clip.Name,
                VolumePercent = Math.Clamp(clip.VolumePercent, 0, Clip.MaxVolumePercent),
                Hotkey = string.IsNullOrWhiteSpace(clip.Hotkey) ? null : clip.Hotkey,
                Duration = clip.Duration < TimeSpan.Zero ? null : clip.Duration,
                Waveform = clip.Waveform ?? Waveform.Empty,
                IsMissing = false,
                CannotPlay = false,
            });
        }

        return result;
    }

    private void KeepBadFile()
    {
        try
        {
            File.Move(FilePath, BadFilePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Could not keep a copy; carry on with the rebuilt list, which replaces the damaged file.
        }
    }
}

/// <summary>The clips that were loaded, and a message to show if the library had to be rebuilt.</summary>
/// <param name="Clips">The clips in tile order.</param>
/// <param name="Message">The exact message to show, or null when nothing went wrong.</param>
public sealed record LibraryLoadResult(IReadOnlyList<Clip> Clips, string? Message)
{
    /// <summary>True when library.json was damaged and the list was rebuilt from the Sounds folder.</summary>
    public bool WasRebuilt => Message is not null;
}
