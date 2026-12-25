namespace Qound.Core.Hotkeys;

/// <summary>
/// Pure state machine for the Set hotkey dialog (frame 12): captures key chords, checks internal and external
/// conflicts, clears with Backspace, and cancels with Esc.
/// </summary>
public sealed class HotkeyDialogModel
{
    private readonly HotkeyOwner owner;
    private readonly KeyChord? initialChord;
    private readonly HotkeyRegistry registry;
    private readonly IHotkeyRegistrar registrar;
    private readonly bool initialConflicted;

    public HotkeyDialogModel(
        HotkeyOwner owner,
        KeyChord? initialChord,
        HotkeyRegistry registry,
        IHotkeyRegistrar registrar,
        bool initialConflicted = false)
    {
        this.owner = owner;
        this.initialChord = initialChord;
        this.registry = registry;
        this.registrar = registrar;
        this.initialConflicted = initialConflicted;
        Chord = initialChord;
        CanSave = true;

        if (initialConflicted && initialChord is { } conflicted)
        {
            ErrorMessage = HotkeyMessages.UsedByOtherApp(conflicted.ToString());
            CanSave = false;
        }
    }

    public KeyChord? Chord { get; private set; }

    public string DisplayText => Chord?.ToString() ?? "";

    public string? ErrorMessage { get; private set; }

    public bool HasError => ErrorMessage is not null;

    public bool CanSave { get; private set; }

    public bool IsCancelled { get; private set; }

    /// <summary>
    /// Processes a pressed key combination. Returns false if the key is ignored (modifier-only, Esc, Backspace).
    /// </summary>
    public bool Press(HotkeyModifiers modifiers, HotkeyKey key)
    {
        if (KeyChord.TryFromVirtualKey(modifiers, (int)key) is not { } chord)
        {
            return false;
        }

        IsCancelled = false;
        Chord = chord;

        var check = registry.Check(chord, owner);
        if (!check.IsFree)
        {
            ErrorMessage = check.FormatError(chord.ToString());
            CanSave = false;
            return true;
        }

        // If this chord is already registered to this owner (and not conflicted), probing would collide with ourselves.
        var alreadyRegisteredToSelf = !initialConflicted
            && initialChord == chord
            && registry.IsOwnedBy(chord, owner);

        if (!alreadyRegisteredToSelf && registrar.IsTakenByOtherApp(chord))
        {
            ErrorMessage = HotkeyMessages.UsedByOtherApp(chord.ToString());
            CanSave = false;
            return true;
        }

        ErrorMessage = null;
        CanSave = true;
        return true;
    }

    /// <summary>Clears the hotkey (Backspace).</summary>
    public void Clear()
    {
        IsCancelled = false;
        Chord = null;
        ErrorMessage = null;
        CanSave = true;
    }

    /// <summary>Cancels editing (Esc) and restores the previous key.</summary>
    public void Cancel()
    {
        IsCancelled = true;
        Chord = initialChord;
        ErrorMessage = null;
        CanSave = true;
    }
}
