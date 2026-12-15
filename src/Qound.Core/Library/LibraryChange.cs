namespace Qound.Core.Library;

/// <summary>What changed in the library.</summary>
public enum LibraryChange
{
    /// <summary>The whole list was loaded.</summary>
    Loaded,
    Added,
    Renamed,
    VolumeChanged,
    HotkeyChanged,
    Removed,
    Moved,

    /// <summary>A memory-only flag changed: missing file or can't be played.</summary>
    StateChanged,

    /// <summary>A clip's length and waveform were filled in.</summary>
    Probed,
}

/// <param name="Change">What changed.</param>
/// <param name="ClipId">The clip it changed, or null when several or all changed.</param>
public sealed class LibraryChangedEventArgs(LibraryChange change, Guid? clipId) : EventArgs
{
    public LibraryChange Change { get; } = change;

    public Guid? ClipId { get; } = clipId;
}

/// <summary>Raised before a clip's copy is deleted, so playback can stop it and let go of the file.</summary>
public sealed class ClipRemovingEventArgs(Clip clip, string fullPath) : EventArgs
{
    public Clip Clip { get; } = clip;

    public string FullPath { get; } = fullPath;
}

/// <summary>The result of a change to one clip.</summary>
/// <param name="Done">True when the change was made and saved.</param>
/// <param name="Message">The exact error to show, or null (also null when a change was simply refused).</param>
public sealed record LibraryEdit(bool Done, string? Message)
{
    public static LibraryEdit Ok { get; } = new(true, null);

    /// <summary>Refused without a message: unknown clip or an empty name.</summary>
    public static LibraryEdit Refused { get; } = new(false, null);

    public static LibraryEdit NotSaved { get; } = new(false, Storage.StorageMessages.NotSaved);
}
