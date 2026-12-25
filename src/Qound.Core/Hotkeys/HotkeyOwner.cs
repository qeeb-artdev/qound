namespace Qound.Core.Hotkeys;

/// <summary>The built-in global hotkey actions.</summary>
public enum HotkeyAction
{
    StopAll,
    ToggleHotkeys,
    OpenQound,
}

/// <summary>What owns a hotkey chord: a library clip or one of the global actions.</summary>
public readonly record struct HotkeyOwner
{
    private HotkeyOwner(Guid clipId, string? clipName, HotkeyAction? action)
    {
        ClipId = clipId;
        ClipName = clipName;
        Action = action;
    }

    public Guid ClipId { get; }

    public string? ClipName { get; }

    public HotkeyAction? Action { get; }

    public bool IsClip => Action is null && ClipId != Guid.Empty;

    public static HotkeyOwner ForClip(Guid clipId, string clipName) => new(clipId, clipName, null);

    public static HotkeyOwner ForAction(HotkeyAction action) => new(Guid.Empty, null, action);

    public bool Equals(HotkeyOwner other) =>
        Action is not null ? Action == other.Action : ClipId != Guid.Empty && ClipId == other.ClipId;

    public override int GetHashCode() =>
        Action is { } action ? HashCode.Combine(1, action) : HashCode.Combine(2, ClipId);

    public bool Matches(HotkeyOwner other) => Equals(other);
}
