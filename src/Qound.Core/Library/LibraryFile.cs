namespace Qound.Core.Library;

/// <summary>What library.json holds: a version and the clips in tile order.</summary>
public sealed record LibraryFile
{
    /// <summary>The library file format version written by this build.</summary>
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;

    /// <summary>The clips, in tile order.</summary>
    public IReadOnlyList<Clip>? Clips { get; init; } = [];
}
