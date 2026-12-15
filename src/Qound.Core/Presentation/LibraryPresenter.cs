using Qound.Core.Audio;
using Qound.Core.Library;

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
    private string searchText = "";
    private volatile string? importProgressText;
    private volatile ImportResult? lastImport;

    /// <param name="library">The loaded library.</param>
    /// <param name="messages">Where errors and information go (the message bar).</param>
    /// <param name="play">Plays a clip; null when no speaker could be opened.</param>
    public LibraryPresenter(ClipLibrary library, MessageQueue messages, Func<ClipRequest, PlayOutcome>? play)
    {
        this.library = library;
        this.messages = messages;
        this.play = play;
        library.Changed += (_, _) => RaiseChanged();
    }

    /// <summary>Raised after any change to what the page shows. See the class notes for the thread.</summary>
    public event EventHandler? Changed;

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
            default:
                if (outcome.Started)
                {
                    library.ClearCannotPlay(clip.Id);
                }

                break;
        }

        return outcome;
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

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
