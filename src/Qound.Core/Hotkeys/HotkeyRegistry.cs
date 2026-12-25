using Qound.Core.Library;
using Qound.Core.Settings;

namespace Qound.Core.Hotkeys;

public enum HotkeyConflictKind
{
    Free,
    UsedByClip,
    UsedByAction,
}

/// <summary>Result of checking whether a chord is already used inside Qound.</summary>
public sealed record HotkeyCheckResult(HotkeyConflictKind Kind, string? ClipName = null, HotkeyAction? Action = null)
{
    public bool IsFree => Kind == HotkeyConflictKind.Free;

    public static HotkeyCheckResult Free { get; } = new(HotkeyConflictKind.Free);

    public string? FormatError(string keyText) => Kind switch
    {
        HotkeyConflictKind.UsedByClip when ClipName is not null => HotkeyMessages.UsedByClip(keyText, ClipName),
        HotkeyConflictKind.UsedByAction when Action is { } action => HotkeyMessages.UsedByAction(keyText, action),
        _ => null,
    };
}

/// <summary>Checks hotkey conflicts across library clips and Qound's three global actions.</summary>
public sealed class HotkeyRegistry
{
    private readonly ClipLibrary library;
    private readonly SettingsStore settings;

    public HotkeyRegistry(ClipLibrary library, SettingsStore settings)
    {
        this.library = library;
        this.settings = settings;
    }

    public HotkeyCheckResult Check(KeyChord chord, HotkeyOwner forOwner)
    {
        var current = settings.Current;
        if (CheckAction(chord, forOwner, HotkeyAction.StopAll, current.StopAllKey) is { } stopConflict)
        {
            return stopConflict;
        }

        if (CheckAction(chord, forOwner, HotkeyAction.ToggleHotkeys, current.ToggleHotkeysKey) is { } toggleConflict)
        {
            return toggleConflict;
        }

        if (CheckAction(chord, forOwner, HotkeyAction.OpenQound, current.OpenQoundKey) is { } openConflict)
        {
            return openConflict;
        }

        foreach (var clip in library.Clips)
        {
            if (forOwner.IsClip && forOwner.ClipId == clip.Id)
            {
                continue;
            }

            if (KeyChord.TryParse(clip.Hotkey, out var existing) && existing == chord)
            {
                return new HotkeyCheckResult(HotkeyConflictKind.UsedByClip, ClipName: clip.Name);
            }
        }

        return HotkeyCheckResult.Free;
    }

    /// <summary>True when <paramref name="chord"/> is the key currently saved for <paramref name="owner"/>.</summary>
    public bool IsOwnedBy(KeyChord chord, HotkeyOwner owner)
    {
        if (owner.Action is { } action)
        {
            var text = action switch
            {
                HotkeyAction.StopAll => settings.Current.StopAllKey,
                HotkeyAction.ToggleHotkeys => settings.Current.ToggleHotkeysKey,
                HotkeyAction.OpenQound => settings.Current.OpenQoundKey,
                _ => null,
            };
            return KeyChord.TryParse(text, out var existing) && existing == chord;
        }

        var clip = library.Clips.FirstOrDefault(c => c.Id == owner.ClipId);
        return clip is not null && KeyChord.TryParse(clip.Hotkey, out var clipChord) && clipChord == chord;
    }

    private static HotkeyCheckResult? CheckAction(
        KeyChord chord,
        HotkeyOwner forOwner,
        HotkeyAction action,
        string? configuredKey)
    {
        if (forOwner.Action == action)
        {
            return null;
        }

        return KeyChord.TryParse(configuredKey, out var existing) && existing == chord
            ? new HotkeyCheckResult(HotkeyConflictKind.UsedByAction, Action: action)
            : null;
    }
}
