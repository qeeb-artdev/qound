using Qound.Core.Audio;
using Qound.Core.Library;
using Qound.Core.Storage;

namespace Qound.Core.Presentation;

/// <summary>One skipped file in the Show list: its name and why it was skipped.</summary>
public sealed record SkippedFileText(string FileName, string Reason);

/// <summary>
/// The Library page's state in plain C#: search, count, empty and no-match states, the status note after an import,
/// import progress, and click-to-play. The WPF view model only mirrors it, so the logic is tested here.
/// <para>
/// <see cref="Changed"/> is raised on whatever thread made the change (imports and library events come from background
/// threads); the app passes it to the UI thread.
/// </para>
/// </summary>
public sealed class LibraryPresenter
{
    public const string NotSupportedReason = "Not a supported sound";
    public const string UnreadableReason = "Couldn't be read";

    private readonly ClipLibrary library;
    private readonly MessageQueue messages;
    private readonly Func<ClipRequest, PlayOutcome>? play;
    private readonly Action? stopAll;
    private readonly Action<Guid>? stopClip;
    private readonly object playbackGate = new();
    private readonly List<ClipPlayback> activePlaybacks = [];
    private bool lastPlaybackNoVirtualMic;
    private string searchText = "";
    private volatile string? importProgressText;
    private volatile ImportResult? lastImport;

    /// <param name="library">The loaded library.</param>
    /// <param name="messages">Where errors and information go (the message bar).</param>
    /// <param name="play">Plays a clip; null when no speaker could be opened.</param>
    /// <param name="stopAll">Stops all playing clips.</param>
    /// <param name="stopClip">Stops a specific clip before removal.</param>
    public LibraryPresenter(
        ClipLibrary library,
        MessageQueue messages,
        Func<ClipRequest, PlayOutcome>? play,
        Action? stopAll = null,
        Action<Guid>? stopClip = null)
    {
        this.library = library;
        this.messages = messages;
        this.play = play;
        this.stopAll = stopAll;
        this.stopClip = stopClip;
        library.Changed += (_, _) => RaiseChanged();
    }

    /// <summary>Raised after any change to what the page shows. See the class notes for the thread.</summary>
    public event EventHandler? Changed;

    /// <summary>Raised when active playback starts or stops (possibly on an audio thread).</summary>
    public event EventHandler? PlaybackChanged;

    /// <summary>The search box text. Filters the tiles as it changes.</summary>
    public string SearchText
    {
        get => searchText;
        set
        {
            var text = value ?? "";
            if (text == searchText)
            {
                return;
            }

            searchText = text;
            RaiseChanged();
        }
    }

    /// <summary>True while the search box holds something other than spaces.</summary>
    public bool IsSearching => SearchText.Trim().Length > 0;

    /// <summary>The tiles to show, in tile order.</summary>
    public IReadOnlyList<Clip> Visible => library.Search(SearchText);

    /// <summary>How many clips the library holds.</summary>
    public int Total => library.Clips.Count;

    /// <summary>No clips at all: the page shows the empty drop zone (frame 7).</summary>
    public bool IsEmpty => Total == 0;

    /// <summary>"12 sounds", "1 sound", or "1 of 12" while searching (frame 9).</summary>
    public string CountText
    {
        get
        {
            var total = Total;
            if (IsSearching)
            {
                return $"{Visible.Count} of {total}";
            }

            return total == 1 ? "1 sound" : $"{total} sounds";
        }
    }

    /// <summary>"No clips match &lt;text&gt;" when a search finds nothing in a library that has clips; otherwise null.</summary>
    public string? NoMatchText =>
        IsSearching && !IsEmpty && Visible.Count == 0 ? LibraryMessages.NoMatches(SearchText.Trim()) : null;

    /// <summary>"6 sounds added" after the last import, or null.</summary>
    public string? AddedNote => lastImport?.AddedNote;

    /// <summary>"2 files skipped (not a supported sound)" after the last import, or null.</summary>
    public string? SkippedNote => lastImport?.SkippedNote;

    /// <summary>The Show list: each skipped file's name and reason.</summary>
    public IReadOnlyList<SkippedFileText> SkippedFiles =>
        lastImport?.Skipped.Select(s => new SkippedFileText(
            Path.GetFileName(s.Path) is { Length: > 0 } name ? name : s.Path,
            s.Reason == SkipReason.NotSupported ? NotSupportedReason : UnreadableReason)).ToArray() ?? [];

    /// <summary>"Adding 3 of 120" while an import runs; null otherwise.</summary>
    public string? ImportProgressText => importProgressText;

    /// <summary>True when no speaker could be opened, so clips can't play.</summary>
    public bool CanPlay => play is not null;

    /// <summary>The clip playback currently shown in the active tile and now playing bar, or null when idle.</summary>
    public ClipPlayback? ActivePlayback
    {
        get
        {
            lock (playbackGate)
            {
                for (var i = activePlaybacks.Count - 1; i >= 0; i--)
                {
                    var candidate = activePlaybacks[i];
                    if (!candidate.IsFinished && !candidate.IsStopped)
                    {
                        return candidate;
                    }
                }

                return null;
            }
        }
    }

    /// <summary>True while a library clip is playing.</summary>
    public bool IsPlaying => ActivePlayback is not null;

    /// <summary>The id of the currently playing clip, or null when idle.</summary>
    public Guid? PlayingClipId => ActivePlayback?.ClipId;

    /// <summary>The current name of the playing clip (reflects renames mid-clip), or null when idle.</summary>
    public string? PlayingClipName
    {
        get
        {
            if (ActivePlayback is not { } active)
            {
                return null;
            }

            return library.Clips.FirstOrDefault(c => c.Id == active.ClipId)?.Name ?? active.Name;
        }
    }

    /// <summary>True when the active playback is also routed to the virtual mic.</summary>
    public bool PlayingHasVirtualMic => ActivePlayback is not null && !lastPlaybackNoVirtualMic;

    /// <summary>Current playback progress from 0 to 1.</summary>
    public double PlaybackProgress => ActivePlayback?.Progress ?? 0d;

    /// <summary>"0:01 / 0:02" while playing (or "0:01" when duration is unknown); empty when idle.</summary>
    public string PlaybackTimeText
    {
        get
        {
            if (ActivePlayback is not { } active)
            {
                return "";
            }

            var position = active.Position;
            return active.Duration is { } duration
                ? TimeText.Progress(position, duration)
                : TimeText.Clip(position);
        }
    }

    /// <summary>The Esc key in the search box: clears it.</summary>
    public void ClearSearch() => SearchText = "";

    /// <summary>Shows the message from loading library.json, if any (the rebuilt library, Q15), as information.</summary>
    public void ShowLoadMessage(LibraryLoadResult result)
    {
        if (result.Message is { } message)
        {
            messages.ShowInfo(message);
        }
    }

    /// <summary>
    /// Imports dropped or picked files and folders. The copying runs on a background thread inside the library. The
    /// notes update when it ends; a full disk or a failed save goes to the message bar as an error.
    /// </summary>
    public async Task ImportAsync(IEnumerable<string> paths)
    {
        var list = paths.ToList();
        if (list.Count == 0)
        {
            return;
        }

        var result = await library.ImportAsync(list, new ProgressReporter(this)).ConfigureAwait(false);
        importProgressText = null;
        lastImport = result;
        if (result.Error is { } error)
        {
            messages.ShowError(error);
        }

        RaiseChanged();
    }

    /// <summary>
    /// Plays a clip once (a click on its tile). A missing copy or a file that can't be decoded shows its message and gets
    /// its badge; a clip that plays loses its can't-play badge. With no speaker, shows the no-speaker message.
    /// </summary>
    public PlayOutcome? Play(Guid clipId)
    {
        var clip = library.Clips.FirstOrDefault(c => c.Id == clipId);
        var path = library.FullPathOf(clipId);
        if (clip is null || path is null)
        {
            return null;
        }

        if (play is null)
        {
            messages.ShowError(AudioMessages.NoSpeaker);
            return null;
        }

        var outcome = play(new ClipRequest(path, clip.Name, clip.VolumePercent / 100f) { ClipId = clip.Id });
        switch (outcome.Error)
        {
            case PlayError.FileMissing:
                messages.ShowError(outcome.Message ?? ClipMessages.FileMissing);
                library.RefreshMissing();
                break;
            case PlayError.CannotDecode:
                messages.ShowError(outcome.Message ?? ClipMessages.CannotDecode(clip.Name));
                library.MarkCannotPlay(clip.Id);
                break;
            case PlayError.NoSpeaker:
                messages.ShowError(outcome.Message ?? AudioMessages.NoSpeaker);
                break;
            default:
                if (outcome.Started)
                {
                    library.ClearCannotPlay(clip.Id);
                    if (outcome.Playback is { } playback)
                    {
                        TrackPlayback(playback, outcome.VirtualMicMissing);
                    }
                }

                break;
        }

        return outcome;
    }

    /// <summary>Stops every playing clip at once.</summary>
    public void StopAll()
    {
        stopAll?.Invoke();
        List<ClipPlayback> snapshot;
        lock (playbackGate)
        {
            snapshot = activePlaybacks.ToList();
        }

        foreach (var playback in snapshot)
        {
            playback.Stop();
        }

        RaisePlaybackChanged();
    }

    /// <summary>Renames a clip. Empty names are ignored; failed saves show "Changes not saved".</summary>
    public bool Rename(Guid id, string name) => ApplyEdit(library.Rename(id, name));

    /// <summary>Sets or clears a clip's hotkey text; failed saves show "Changes not saved".</summary>
    public bool SetHotkey(Guid id, string? hotkey) => ApplyEdit(library.SetHotkey(id, hotkey));

    /// <summary>Updates the volume of any playing copy mid-clip without writing to disk.</summary>
    public void PreviewVolume(Guid id, int percent)
    {
        var level = Math.Clamp(percent, 0, Clip.MaxVolumePercent) / 100f;
        lock (playbackGate)
        {
            foreach (var playback in activePlaybacks)
            {
                if (playback.ClipId == id && !playback.IsFinished && !playback.IsStopped)
                {
                    playback.Volume = level;
                }
            }
        }
    }

    /// <summary>Sets clip volume (0 to 150%), updates any playing copy, and saves.</summary>
    public bool SetVolume(Guid id, int percent)
    {
        PreviewVolume(id, percent);
        return ApplyEdit(library.SetVolume(id, percent));
    }

    /// <summary>Moves a clip to <paramref name="newIndex"/> and saves the order immediately.</summary>
    public bool Move(Guid id, int newIndex) => ApplyEdit(library.Move(id, newIndex));

    /// <summary>Stops the clip if playing and removes it (deletes Qound's copy only).</summary>
    public bool Remove(Guid id)
    {
        stopClip?.Invoke(id);
        List<ClipPlayback> matching;
        lock (playbackGate)
        {
            matching = activePlaybacks.Where(p => p.ClipId == id).ToList();
        }

        foreach (var playback in matching)
        {
            playback.Stop();
        }

        return ApplyEdit(library.Remove(id));
    }

    /// <summary>
    /// Returns Qound's copy path for Show in folder, or null (with the missing-file message) if the copy is gone.
    /// </summary>
    public string? PathForFolder(Guid id)
    {
        library.RefreshMissing();
        var clip = library.Clips.FirstOrDefault(c => c.Id == id);
        if (clip is null)
        {
            return null;
        }

        if (clip.IsMissing)
        {
            messages.ShowError(ClipMessages.FileMissing);
            return null;
        }

        return library.FullPathOf(id);
    }

    private bool ApplyEdit(LibraryEdit edit)
    {
        if (edit == LibraryEdit.NotSaved)
        {
            messages.ShowError(StorageMessages.NotSaved);
        }

        return edit.Done;
    }

    private void TrackPlayback(ClipPlayback playback, bool noVirtualMic)
    {
        var added = false;
        lock (playbackGate)
        {
            if (!playback.IsFinished)
            {
                activePlaybacks.Add(playback);
                lastPlaybackNoVirtualMic = noVirtualMic;
                added = true;
            }
        }

        if (added)
        {
            playback.Finished += OnPlaybackFinished;
            if (playback.IsFinished)
            {
                RemovePlayback(playback);
            }
            else
            {
                RaisePlaybackChanged();
            }
        }
    }

    private void OnPlaybackFinished(object? sender, EventArgs e)
    {
        if (sender is ClipPlayback playback)
        {
            playback.Finished -= OnPlaybackFinished;
            RemovePlayback(playback);
        }
    }

    private void RemovePlayback(ClipPlayback playback)
    {
        bool removed;
        lock (playbackGate)
        {
            removed = activePlaybacks.Remove(playback);
        }

        if (removed)
        {
            RaisePlaybackChanged();
        }
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    private void RaisePlaybackChanged() => PlaybackChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>Reports at once on the import thread (unlike Progress&lt;T&gt;); the app marshals Changed itself.</summary>
    private sealed class ProgressReporter(LibraryPresenter owner) : IProgress<ImportProgress>
    {
        public void Report(ImportProgress value)
        {
            owner.importProgressText = value.CurrentFile is null || value.Total == 0
                ? null
                : $"Adding {value.Done + 1} of {value.Total}";
            owner.RaiseChanged();
        }
    }
}
