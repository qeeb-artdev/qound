namespace Qound.Core.Storage;

/// <summary>The exact storage wording from the behaviour spec, shared by the settings and library stores.</summary>
public static class StorageMessages
{
    /// <summary>A save failed (disk full, folder locked), so the change was not kept (Q39).</summary>
    public const string NotSaved = "Changes not saved. Check your storage remaining.";
}
