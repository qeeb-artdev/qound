namespace Qound.Core.Library;

/// <summary>Why a dropped file was not added.</summary>
public enum SkipReason
{
    /// <summary>Not MP3, WAV, OGG or FLAC.</summary>
    NotSupported,

    /// <summary>A sound file that could not be read: locked, empty, damaged or gone.</summary>
    Unreadable,
}

/// <param name="Path">The full path that was dropped or found in a dropped folder.</param>
/// <param name="Reason">Why it was skipped, for the Show list.</param>
public sealed record SkippedFile(string Path, SkipReason Reason);

/// <summary>How far an import has got: <paramref name="Done"/> of <paramref name="Total"/> files.</summary>
/// <param name="CurrentFile">The file name being added now, or null when finished.</param>
public sealed record ImportProgress(int Done, int Total, string? CurrentFile);

/// <summary>What an import did, and the exact wording to show.</summary>
public sealed record ImportResult
{
    public static ImportResult Empty { get; } = new();

    /// <summary>The clips added and saved, in the order they were added.</summary>
    public IReadOnlyList<Clip> Added { get; init; } = [];

    /// <summary>Files not added, with the reason for each (the Show list).</summary>
    public IReadOnlyList<SkippedFile> Skipped { get; init; } = [];

    /// <summary>The file that hit a full disk and stopped the import, or null.</summary>
    public string? StoppedAt { get; init; }

    /// <summary>True when the import was cancelled before every file was looked at.</summary>
    public bool Cancelled { get; init; }

    /// <summary>"6 sounds added", or null when nothing was added.</summary>
    public string? AddedNote => Added.Count > 0 ? LibraryMessages.Added(Added.Count) : null;

    /// <summary>"2 files skipped (not a supported sound)", or null when nothing was skipped.</summary>
    public string? SkippedNote => Skipped.Count > 0 ? LibraryMessages.Skipped(Skipped.Count) : null;

    /// <summary>An error for the message bar: not enough space, or changes not saved. Null when there is none.</summary>
    public string? Error { get; init; }
}
