using Qound.Core.Library;
using Qound.Core.Presentation;
using Qound.Core.Settings;
using Qound.Core.Storage;

namespace Qound.Core.Hotkeys;

/// <summary>Actions triggered when a registered global or clip hotkey is pressed.</summary>
public interface IHotkeyActions
{
    void PlayClip(Guid clipId);

    void StopAll();

    void OpenQound();
}

/// <summary>
/// Registers global and clip hotkeys through <see cref="IHotkeyRegistrar"/>, reacts to library and settings changes,
/// keeps global keys active when clip hotkeys are off (Q12), and tracks startup conflicts (Q13).
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private readonly ClipLibrary library;
    private readonly SettingsStore settings;
    private readonly IHotkeyRegistrar registrar;
    private readonly MessageQueue messages;
    private readonly IHotkeyActions actions;
    private readonly object gate = new();
    private readonly Dictionary<int, RegisteredHotkey> registered = [];
    private readonly Dictionary<(Guid ClipId, KeyChord Chord), bool> reportedClipConflicts = [];
    private readonly Dictionary<HotkeyAction, KeyChord> reportedActionConflicts = [];
    private HashSet<Guid> conflictedClipIds = [];
    private int nextId = 10;
    private int captureDepth;
    private bool started;
    private bool disposed;

    public HotkeyService(
        ClipLibrary library,
        SettingsStore settings,
        IHotkeyRegistrar registrar,
        MessageQueue messages,
        IHotkeyActions actions)
    {
        this.library = library;
        this.settings = settings;
        this.registrar = registrar;
        this.messages = messages;
        this.actions = actions;
    }

    /// <summary>Raised when the set of clip ids whose saved key failed OS registration changes.</summary>
    public event EventHandler? ConflictedClipsChanged;

    /// <summary>Clip ids whose saved hotkey could not be registered (e.g. taken by another app).</summary>
    public IReadOnlySet<Guid> ConflictedClipIds
    {
        get
        {
            lock (gate)
            {
                return conflictedClipIds.ToHashSet();
            }
        }
    }

    /// <summary>Begins listening for changes and registers all active hotkeys.</summary>
    public void Start()
    {
        lock (gate)
        {
            if (disposed || started)
            {
                return;
            }

            started = true;
            registrar.Pressed += OnPressed;
            library.Changed += OnLibraryChanged;
            settings.Changed += OnSettingsChanged;
        }

        Sync();
    }

    /// <summary>
    /// Temporarily unregisters Qound's hotkeys while the Set hotkey dialog is capturing input so pressing an already
    /// bound Qound key reaches the dialog instead of triggering its action.
    /// </summary>
    public void BeginCapture()
    {
        lock (gate)
        {
            if (disposed || !started)
            {
                return;
            }

            captureDepth++;
            if (captureDepth == 1)
            {
                foreach (var id in registered.Keys.ToArray())
                {
                    registrar.Unregister(id);
                }

                registered.Clear();
            }
        }
    }

    /// <summary>Resumes hotkey registration after the Set hotkey dialog closes.</summary>
    public void EndCapture()
    {
        var shouldSync = false;
        lock (gate)
        {
            if (disposed || !started || captureDepth == 0)
            {
                return;
            }

            captureDepth--;
            shouldSync = captureDepth == 0;
        }

        if (shouldSync)
        {
            Sync();
        }
    }

    /// <summary>Re-synchronizes registered hotkeys with the current library and settings.</summary>
    public void Sync()
    {
        List<string> newErrors = [];
        var conflictsChanged = false;

        lock (gate)
        {
            if (disposed || !started || captureDepth > 0)
            {
                return;
            }

            var currentSettings = settings.Current;
            var desired = BuildDesired(currentSettings, library.Clips);

            // Unregister any entry that is no longer desired or whose chord changed.
            var toRemove = new List<int>();
            foreach (var (id, existing) in registered)
            {
                if (!desired.TryGetValue(existing.Owner, out var wantedChord) || wantedChord != existing.Chord)
                {
                    toRemove.Add(id);
                }
            }

            foreach (var id in toRemove)
            {
                registrar.Unregister(id);
                registered.Remove(id);
            }

            // Clear reported conflicts for owners whose key changed or was cleared.
            PruneReportedConflicts(desired);

            var nextConflicted = new HashSet<Guid>();
            foreach (var (owner, chord) in desired)
            {
                if (IsAlreadyRegistered(owner, chord))
                {
                    continue;
                }

                var id = AllocateId(owner);
                var result = registrar.TryRegister(id, chord);
                if (result == RegisterResult.Ok)
                {
                    registered[id] = new RegisteredHotkey(id, owner, chord);
                    continue;
                }

                if (owner.IsClip)
                {
                    nextConflicted.Add(owner.ClipId);
                    var key = (owner.ClipId, chord);
                    if (reportedClipConflicts.TryAdd(key, true))
                    {
                        newErrors.Add(HotkeyMessages.UsedByOtherApp(chord.ToString()));
                    }
                }
                else if (owner.Action is { } action)
                {
                    if (!reportedActionConflicts.TryGetValue(action, out var prev) || prev != chord)
                    {
                        reportedActionConflicts[action] = chord;
                        newErrors.Add(HotkeyMessages.UsedByOtherApp(chord.ToString()));
                    }
                }
            }

            if (!conflictedClipIds.SetEquals(nextConflicted))
            {
                conflictedClipIds = nextConflicted;
                conflictsChanged = true;
            }
        }

        foreach (var error in newErrors)
        {
            messages.ShowError(error);
        }

        if (conflictsChanged)
        {
            ConflictedClipsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            if (started)
            {
                registrar.Pressed -= OnPressed;
                library.Changed -= OnLibraryChanged;
                settings.Changed -= OnSettingsChanged;
            }

            foreach (var id in registered.Keys.ToArray())
            {
                registrar.Unregister(id);
            }

            registered.Clear();
            conflictedClipIds.Clear();
        }
    }

    private void OnLibraryChanged(object? sender, LibraryChangedEventArgs e) => Sync();

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e) => Sync();

    private void OnPressed(object? sender, int id)
    {
        HotkeyOwner? target = null;
        var hotkeysOn = false;
        lock (gate)
        {
            if (disposed || !registered.TryGetValue(id, out var entry))
            {
                return;
            }

            target = entry.Owner;
            hotkeysOn = settings.Current.HotkeysOn;
        }

        if (target is not { } owner)
        {
            return;
        }

        switch (owner.Action)
        {
            case HotkeyAction.StopAll:
                actions.StopAll();
                break;
            case HotkeyAction.ToggleHotkeys:
                ToggleHotkeys();
                break;
            case HotkeyAction.OpenQound:
                actions.OpenQound();
                break;
            case null when owner.IsClip && hotkeysOn:
                actions.PlayClip(owner.ClipId);
                break;
        }
    }

    private void ToggleHotkeys()
    {
        try
        {
            settings.Update(s => s with { HotkeysOn = !s.HotkeysOn });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            messages.ShowError(StorageMessages.NotSaved);
        }
    }

    private static Dictionary<HotkeyOwner, KeyChord> BuildDesired(
        QoundSettings currentSettings,
        IReadOnlyList<Clip> clips)
    {
        var desired = new Dictionary<HotkeyOwner, KeyChord>();
        AddAction(desired, HotkeyAction.StopAll, currentSettings.StopAllKey);
        AddAction(desired, HotkeyAction.ToggleHotkeys, currentSettings.ToggleHotkeysKey);
        AddAction(desired, HotkeyAction.OpenQound, currentSettings.OpenQoundKey);

        if (currentSettings.HotkeysOn)
        {
            foreach (var clip in clips)
            {
                if (KeyChord.TryParse(clip.Hotkey, out var chord))
                {
                    desired[HotkeyOwner.ForClip(clip.Id, clip.Name)] = chord;
                }
            }
        }

        return desired;
    }

    private static void AddAction(Dictionary<HotkeyOwner, KeyChord> desired, HotkeyAction action, string? keyText)
    {
        if (KeyChord.TryParse(keyText, out var chord))
        {
            desired[HotkeyOwner.ForAction(action)] = chord;
        }
    }

    private bool IsAlreadyRegistered(HotkeyOwner owner, KeyChord chord) =>
        registered.Values.Any(r => r.Owner.Matches(owner) && r.Chord == chord);

    private void PruneReportedConflicts(Dictionary<HotkeyOwner, KeyChord> desired)
    {
        foreach (var key in reportedClipConflicts.Keys.ToArray())
        {
            var stillWanted = desired.Any(kv => kv.Key.ClipId == key.ClipId && kv.Value == key.Chord);
            if (!stillWanted)
            {
                reportedClipConflicts.Remove(key);
            }
        }

        foreach (var (action, chord) in reportedActionConflicts.ToArray())
        {
            var owner = HotkeyOwner.ForAction(action);
            if (!desired.TryGetValue(owner, out var wanted) || wanted != chord)
            {
                reportedActionConflicts.Remove(action);
            }
        }
    }

    private int AllocateId(HotkeyOwner owner) => owner.Action switch
    {
        HotkeyAction.StopAll => 1,
        HotkeyAction.ToggleHotkeys => 2,
        HotkeyAction.OpenQound => 3,
        _ => nextId++,
    };

    private sealed record RegisteredHotkey(int Id, HotkeyOwner Owner, KeyChord Chord);
}
