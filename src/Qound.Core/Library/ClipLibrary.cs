using System.Runtime.ExceptionServices;
using Qound.Core.Storage;

namespace Qound.Core.Library;

/// <summary>
/// The user's clips in memory, in tile order, and every change to them. Every change is saved to library.json first;
/// if the save fails, nothing changes in memory and the "Changes not saved" message comes back (same rule as
/// settings). One lock serializes changes; imports run one at a time on a background thread.
/// <para>
/// Events are raised outside the lock, on the thread that made the change (a background thread for imports and
/// probes). The app passes them to the UI thread.
/// </para>
/// </summary>
public sealed class ClipLibrary
{
    /// <summary>The longest file name stem written to the Sounds folder. The clip name itself is never cut.</summary>
    public const int MaxFileStemLength = 100;

    private const string FallbackStem = "Sound";

    private readonly LibraryStore store;
    private readonly IClipProbe probe;
    private readonly IClipFiles files;
    private readonly TimeProvider time;
    private readonly object gate = new();
    private readonly SemaphoreSlim importGate = new(1, 1);

    private List<Clip> clips = [];
    private List<string> deleteLater = [];

    public ClipLibrary(LibraryStore store, IClipProbe probe, IClipFiles files, TimeProvider time)
    {
        this.store = store;
        this.probe = probe;
        this.files = files;
        this.time = time;
    }

    /// <summary>The library for the real %AppData%\Qound folder.</summary>
    public static ClipLibrary CreateDefault() =>
        new(LibraryStore.CreateDefault(), new NAudioClipProbe(), new ClipFiles(), TimeProvider.System);

    /// <summary>Raised after any change. See the class notes for the thread.</summary>
    public event EventHandler<LibraryChangedEventArgs>? Changed;

    /// <summary>Raised before a clip's copy is deleted, so its playback can be stopped and the file let go.</summary>
    public event EventHandler<ClipRemovingEventArgs>? Removing;

    public string SoundsFolder => store.SoundsFolder;

    /// <summary>A snapshot of the clips in tile order.</summary>
    public IReadOnlyList<Clip> Clips
    {
        get
        {
            lock (gate)
            {
                return clips.ToArray();
            }
        }
    }

    /// <summary>File names still waiting to be deleted from Sounds.</summary>
    public IReadOnlyList<string> DeleteLater
    {
        get
        {
            lock (gate)
            {
                return deleteLater.ToArray();
            }
        }
    }

    /// <summary>
    /// Loads library.json. Removes copies left half-written by a crash (*.part), retries deleting the copies of
    /// removed clips, and marks clips whose copy is gone. Clips with an unknown length (after a rebuild) are filled in
    /// by <see cref="ProbeUnknownAsync"/>, which the app starts in the background after this.
    /// </summary>
    public LibraryLoadResult Load()
    {
        LibraryLoadResult result;
        lock (gate)
        {
            DeletePartFiles();
            result = store.Load();
            clips = result.Clips.Select(c => c with { IsMissing = !files.Exists(PathOf(c)) }).ToList();
            deleteLater = result.DeleteLater.ToList();
            RetryDeleteLater();
        }

        Raise(LibraryChange.Loaded, null);
        return result;
    }

    /// <summary>
    /// Probes every clip whose length is unknown and saves what it finds. A clip that can't be decoded is marked
    /// can't-be-played (memory only). Returns how many clips were filled in.
    /// </summary>
    public Task<int> ProbeUnknownAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() => ProbeUnknown(cancellationToken), cancellationToken);

    /// <summary>
    /// Copies the files and folders (with their subfolders, in path order) into Sounds and adds them as clips. Imports
    /// run one at a time; a second call waits for the first. The clips copied so far are saved however the import ends
    /// (finished, cancelled, disk full or an unexpected error), so no copy is left without an entry. If that save
    /// fails, the new copies are deleted and the result carries "Changes not saved".
    /// </summary>
    public async Task<ImportResult> ImportAsync(
        IEnumerable<string> paths, IProgress<ImportProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var list = paths.ToList();
        try
        {
            await importGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return ImportResult.Empty with { Cancelled = true };
        }

        try
        {
            return await Task.Run(() => Import(list, progress, cancellationToken), CancellationToken.None)
                .ConfigureAwait(false);
        }
        finally
        {
            importGate.Release();
        }
    }

    /// <summary>Renames a clip. Only the name shown changes; the copy keeps its file name. Empty names are refused.</summary>
    public LibraryEdit Rename(Guid id, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return LibraryEdit.Refused;
        }

        var trimmed = name.Trim();
        return Change(id, LibraryChange.Renamed, c => c with { Name = trimmed });
    }

    /// <summary>Sets the clip volume, kept between 0 and 150%.</summary>
    public LibraryEdit SetVolume(Guid id, int percent) =>
        Change(id, LibraryChange.VolumeChanged, c => c with { VolumePercent = Math.Clamp(percent, 0, Clip.MaxVolumePercent) });

    /// <summary>Stores the clip's hotkey as key-chip text ("Ctrl+Num1"), or clears it with null. No conflict checks here.</summary>
    public LibraryEdit SetHotkey(Guid id, string? hotkey)
    {
        var text = string.IsNullOrWhiteSpace(hotkey) ? null : hotkey.Trim();
        return Change(id, LibraryChange.HotkeyChanged, c => c with { Hotkey = text });
    }

    /// <summary>Moves a clip to <paramref name="newIndex"/> (clamped to the list) and saves the order.</summary>
    public LibraryEdit Move(Guid id, int newIndex)
    {
        LibraryEdit result;
        lock (gate)
        {
            var index = IndexOf(id);
            if (index < 0)
            {
                return LibraryEdit.Refused;
            }

            var updated = clips.ToList();
            var clip = updated[index];
            updated.RemoveAt(index);
            updated.Insert(Math.Clamp(newIndex, 0, updated.Count), clip);
            result = TrySave(updated, deleteLater) ? LibraryEdit.Ok : LibraryEdit.NotSaved;
            if (result.Done)
            {
                clips = updated;
            }
        }

        if (result.Done)
        {
            Raise(LibraryChange.Moved, id);
        }

        return result;
    }

    /// <summary>
    /// Removes a clip and deletes Qound's copy (never the original). Its hotkey goes with it. <see cref="Removing"/> is
    /// raised first. If the copy can't be deleted now, it is deleted at the next start.
    /// </summary>
    public LibraryEdit Remove(Guid id)
    {
        Clip? clip;
        lock (gate)
        {
            clip = Find(id);
        }

        if (clip is null)
        {
            return LibraryEdit.Refused;
        }

        Removing?.Invoke(this, new ClipRemovingEventArgs(clip, PathOf(clip)));

        lock (gate)
        {
            var index = IndexOf(id);
            if (index < 0)
            {
                return LibraryEdit.Refused;
            }

            clip = clips[index];
            var updated = clips.ToList();
            updated.RemoveAt(index);

            // Another entry may share the copy (a hand-edited file); then the copy stays.
            var shared = updated.Any(c => SameFile(c.FileName, clip.FileName));
            var pending = deleteLater.ToList();
            if (!shared && !pending.Any(n => SameFile(n, clip.FileName)))
            {
                pending.Add(clip.FileName);
            }

            // Saved with the copy listed first, so a crash between saving and deleting still deletes it at the next start.
            if (!TrySave(updated, shared ? deleteLater : pending))
            {
                return LibraryEdit.NotSaved;
            }

            clips = updated;
            deleteLater = shared ? deleteLater : pending;
            if (!shared && TryDeleteCopy(clip.FileName))
            {
                var remaining = deleteLater.Where(n => !SameFile(n, clip.FileName)).ToList();
                if (TrySave(clips, remaining))
                {
                    deleteLater = remaining;
                }
            }
        }

        Raise(LibraryChange.Removed, id);
        return LibraryEdit.Ok;
    }

    /// <summary>Clips whose name contains <paramref name="text"/>, ignoring case, in tile order. Empty text gives all.</summary>
    public IReadOnlyList<Clip> Search(string? text)
    {
        var query = text?.Trim() ?? "";
        lock (gate)
        {
            return query.Length == 0
                ? clips.ToArray()
                : clips.Where(c => c.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        }
    }

    /// <summary>Checks every clip's copy again and updates the missing flags. Returns true if any flag changed.</summary>
    public bool RefreshMissing()
    {
        bool changed;
        lock (gate)
        {
            var updated = clips.Select(c => c with { IsMissing = !files.Exists(PathOf(c)) }).ToList();
            changed = !updated.SequenceEqual(clips);
            clips = updated;
        }

        if (changed)
        {
            Raise(LibraryChange.StateChanged, null);
        }

        return changed;
    }

    /// <summary>Marks a clip as can't-be-played after a failed play. Memory only; never saved.</summary>
    public void MarkCannotPlay(Guid id) => SetFlag(id, c => c with { CannotPlay = true });

    /// <summary>Clears the can't-be-played badge after the clip played again.</summary>
    public void ClearCannotPlay(Guid id) => SetFlag(id, c => c with { CannotPlay = false });

    /// <summary>The full path of the clip's copy in Sounds, or null for an unknown clip.</summary>
    public string? FullPathOf(Guid id)
    {
        lock (gate)
        {
            var clip = Find(id);
            return clip is null ? null : PathOf(clip);
        }
    }

    private ImportResult Import(List<string> paths, IProgress<ImportProgress>? progress, CancellationToken ct)
    {
        var added = new List<Clip>();
        var skipped = new List<SkippedFile>();
        string? stoppedAt = null;
        var cancelled = false;
        Exception? unexpected = null;
        var found = Expand(paths, skipped);
        Directory.CreateDirectory(SoundsFolder);

        try
        {
            for (var i = 0; i < found.Count; i++)
            {
                if (ct.IsCancellationRequested)
                {
                    cancelled = true;
                    break;
                }

                var source = found[i];
                progress?.Report(new ImportProgress(i, found.Count, Path.GetFileName(source)));
                if (!SoundTypes.IsSupported(source))
                {
                    skipped.Add(new SkippedFile(source, SkipReason.NotSupported));
                    continue;
                }

                ProbeResult probed;
                try
                {
                    probed = probe.Probe(source, ct);
                }
                catch (OperationCanceledException)
                {
                    cancelled = true;
                    break;
                }
                catch (Exception)
                {
                    skipped.Add(new SkippedFile(source, SkipReason.Unreadable));
                    continue;
                }

                var (name, fileName) = NamesFor(source, added);
                try
                {
                    files.Copy(source, Path.Combine(SoundsFolder, fileName), ct);
                }
                catch (DiskFullException)
                {
                    stoppedAt = source;
                    break;
                }
                catch (OperationCanceledException)
                {
                    cancelled = true;
                    break;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    skipped.Add(new SkippedFile(source, SkipReason.Unreadable));
                    continue;
                }

                added.Add(new Clip
                {
                    Id = Guid.NewGuid(),
                    Name = name,
                    FileName = fileName,
                    Duration = probed.Duration,
                    Waveform = probed.Waveform,
                    AddedAt = time.GetUtcNow(),
                });
            }
        }
        catch (Exception ex)
        {
            unexpected = ex;
        }

        var saved = Commit(added);
        if (unexpected is not null)
        {
            ExceptionDispatchInfo.Throw(unexpected);
        }

        progress?.Report(new ImportProgress(found.Count, found.Count, null));
        var error = !saved
            ? StorageMessages.NotSaved
            : stoppedAt is not null ? LibraryMessages.NotEnoughSpace(Path.GetFileName(stoppedAt)) : null;
        return new ImportResult
        {
            Added = saved ? added : [],
            Skipped = skipped,
            StoppedAt = stoppedAt,
            Cancelled = cancelled,
            Error = error,
        };
    }

    /// <summary>Saves the new clips after the current ones. If that fails, deletes their copies.</summary>
    private bool Commit(List<Clip> added)
    {
        if (added.Count == 0)
        {
            return true;
        }

        bool saved;
        lock (gate)
        {
            var updated = clips.Concat(added).ToList();
            saved = TrySave(updated, deleteLater);
            if (saved)
            {
                clips = updated;
            }
        }

        if (!saved)
        {
            foreach (var clip in added)
            {
                TryDeleteCopy(clip.FileName);
            }

            return false;
        }

        Raise(LibraryChange.Added, added.Count == 1 ? added[0].Id : null);
        return true;
    }

    /// <summary>Files first as given; folders become their files and their subfolders' files, in path order.</summary>
    private static List<string> Expand(List<string> paths, List<SkippedFile> skipped)
    {
        var result = new List<string>();
        foreach (var path in paths)
        {
            if (Directory.Exists(path))
            {
                var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
                result.AddRange(Directory.EnumerateFiles(path, "*", options)
                    .Where(f => !f.EndsWith(ClipFiles.PartSuffix, StringComparison.OrdinalIgnoreCase))
                    .Order(StringComparer.OrdinalIgnoreCase));
            }
            else if (File.Exists(path))
            {
                result.Add(path);
            }
            else
            {
                skipped.Add(new SkippedFile(path, SoundTypes.IsSupported(path) ? SkipReason.Unreadable : SkipReason.NotSupported));
            }
        }

        return result;
    }

    /// <summary>
    /// The clip name (file name without extension, made unique with " (2)", " (3)") and the file name of the copy.
    /// Only the file name is cut to 100 characters and cleaned of characters Windows refuses.
    /// </summary>
    private (string Name, string FileName) NamesFor(string source, List<Clip> added)
    {
        var baseName = Path.GetFileNameWithoutExtension(source).Trim();
        if (baseName.Length == 0)
        {
            baseName = Path.GetFileName(source).Trim();
        }

        lock (gate)
        {
            var names = new HashSet<string>(clips.Concat(added).Select(c => c.Name), StringComparer.OrdinalIgnoreCase);
            var name = Unique(baseName, n => names.Contains(n));

            var taken = new HashSet<string>(
                clips.Concat(added).Select(c => c.FileName).Concat(deleteLater), StringComparer.OrdinalIgnoreCase);
            var stem = FileStem(name);
            var extension = Path.GetExtension(source).ToLowerInvariant();
            var fileName = Unique(stem, s => taken.Contains(s + extension) || files.Exists(Path.Combine(SoundsFolder, s + extension)))
                + extension;
            return (name, fileName);
        }
    }

    private static string Unique(string first, Func<string, bool> isTaken)
    {
        if (!isTaken(first))
        {
            return first;
        }

        for (var n = 2; ; n++)
        {
            var candidate = $"{first} ({n})";
            if (!isTaken(candidate))
            {
                return candidate;
            }
        }
    }

    /// <summary>A safe file name stem for <paramref name="name"/>, at most 100 characters.</summary>
    public static string FileStem(string name)
    {
        var chars = name.Select(c => c < ' ' || "<>:\"/\\|?*".Contains(c) ? '_' : c).ToArray();
        var stem = new string(chars).Trim();
        if (stem.Length > MaxFileStemLength)
        {
            stem = stem[..MaxFileStemLength];
        }

        stem = stem.TrimEnd('.', ' ');
        if (stem.Length == 0)
        {
            stem = FallbackStem;
        }

        // Windows device names (CON, NUL, COM1 ...) can't be file names; a test extension shows whether it is one.
        if (!ClipFileNames.IsPlain(stem + ".mp3"))
        {
            stem += "_";
        }

        return stem;
    }

    private int ProbeUnknown(CancellationToken ct)
    {
        List<Clip> unknown;
        lock (gate)
        {
            unknown = clips.Where(c => c.Duration is null && !c.IsMissing).ToList();
        }

        var filled = 0;
        foreach (var clip in unknown)
        {
            ct.ThrowIfCancellationRequested();
            ProbeResult result;
            try
            {
                result = probe.Probe(PathOf(clip), ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                MarkCannotPlay(clip.Id);
                continue;
            }

            if (Change(clip.Id, LibraryChange.Probed, c => c with { Duration = result.Duration, Waveform = result.Waveform }).Done)
            {
                filled++;
            }
        }

        return filled;
    }

    private LibraryEdit Change(Guid id, LibraryChange kind, Func<Clip, Clip> change)
    {
        lock (gate)
        {
            var index = IndexOf(id);
            if (index < 0)
            {
                return LibraryEdit.Refused;
            }

            var updated = clips.ToList();
            updated[index] = change(updated[index]);
            if (!TrySave(updated, deleteLater))
            {
                return LibraryEdit.NotSaved;
            }

            clips = updated;
        }

        Raise(kind, id);
        return LibraryEdit.Ok;
    }

    private void SetFlag(Guid id, Func<Clip, Clip> change)
    {
        bool changed;
        lock (gate)
        {
            var index = IndexOf(id);
            if (index < 0)
            {
                return;
            }

            var updated = change(clips[index]);
            changed = updated != clips[index];
            if (changed)
            {
                clips = clips.ToList();
                clips[index] = updated;
            }
        }

        if (changed)
        {
            Raise(LibraryChange.StateChanged, id);
        }
    }

    private bool TrySave(IReadOnlyList<Clip> list, IReadOnlyList<string> pending)
    {
        try
        {
            store.Save(list, pending);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Retries deleting the copies of removed clips. Only plain names inside Sounds, never a file in use.</summary>
    private void RetryDeleteLater()
    {
        if (deleteLater.Count == 0)
        {
            return;
        }

        var remaining = deleteLater
            .Where(name => !ClipFileNames.IsPlain(name) ? false
                : clips.Any(c => SameFile(c.FileName, name)) ? false
                : !TryDeleteCopy(name))
            .ToList();
        if (remaining.Count != deleteLater.Count && TrySave(clips, remaining))
        {
            deleteLater = remaining;
        }
    }

    /// <summary>Deletes a copy in Sounds by its plain file name. Anything that isn't a plain name is never deleted.</summary>
    private bool TryDeleteCopy(string fileName)
    {
        if (!ClipFileNames.IsPlain(fileName))
        {
            return false;
        }

        try
        {
            files.Delete(Path.Combine(SoundsFolder, fileName));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void DeletePartFiles()
    {
        if (!Directory.Exists(SoundsFolder))
        {
            return;
        }

        foreach (var part in Directory.EnumerateFiles(SoundsFolder, "*" + ClipFiles.PartSuffix))
        {
            try
            {
                File.Delete(part);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Tried again at the next load.
            }
        }
    }

    private string PathOf(Clip clip) => Path.Combine(SoundsFolder, clip.FileName);

    private int IndexOf(Guid id) => clips.FindIndex(c => c.Id == id);

    private Clip? Find(Guid id) => clips.Find(c => c.Id == id);

    private static bool SameFile(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private void Raise(LibraryChange change, Guid? id) => Changed?.Invoke(this, new LibraryChangedEventArgs(change, id));
}
