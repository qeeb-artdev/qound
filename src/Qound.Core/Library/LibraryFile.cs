using System.Text.Json.Serialization;

namespace Qound.Core.Library;

/// <summary>What library.json holds: a version and the clips in tile order.</summary>
public sealed record LibraryFile
{
    /// <summary>The library file format version written by this build.</summary>
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;

    /// <summary>The clips, in tile order.</summary>
    public IReadOnlyList<Clip>? Clips { get; init; } = [];

    /// <summary>
    /// File names in Sounds whose clips were removed but whose copies could not be deleted yet (for example locked by
    /// another app). Qound tries again at the next start. Left out of the file when there are none.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? DeleteLater { get; init; }
}
