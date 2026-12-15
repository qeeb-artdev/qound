namespace Qound.Core.Library;

/// <summary>The exact library wording from the behaviour spec and the owner's decisions (Q15, Q19).</summary>
public static class LibraryMessages
{
    public const string Rebuilt = "Your library was rebuilt because its file was damaged.";

    /// <summary>"6 sounds added", or "1 sound added".</summary>
    public static string Added(int count) => count == 1 ? "1 sound added" : $"{count} sounds added";

    /// <summary>"2 files skipped (not a supported sound)", or "1 file skipped (not a supported sound)".</summary>
    public static string Skipped(int count) =>
        count == 1 ? "1 file skipped (not a supported sound)" : $"{count} files skipped (not a supported sound)";

    /// <summary>"No clips match &lt;text&gt;".</summary>
    public static string NoMatches(string text) => $"No clips match {text}";

    /// <summary>The question asked once before a clip is removed.</summary>
    public static string ConfirmRemove(string clipName) =>
        $"Remove {clipName}? This deletes Qound's copy, not your original file.";

    /// <summary>The disk filled up while copying <paramref name="fileName"/>, so the import stopped.</summary>
    public static string NotEnoughSpace(string fileName) => $"Not enough space to copy {fileName}.";
}
