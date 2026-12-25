using Qound.Core.Presentation;
using Qound.Core.Settings;

namespace Qound.Core.Devices;

/// <summary>
/// Watches <see cref="IDeviceCatalog"/> and <see cref="SettingsStore"/>, debouncing OS notification storms to one
/// refresh per 250 ms. Applies fallback messages when a chosen Speaker or Mic disconnects, switches back automatically
/// when it returns, and updates Virtual Mic availability live.
/// </summary>
public sealed class DeviceWatcher : IDisposable
{
    public static readonly TimeSpan DebounceDelay = TimeSpan.FromMilliseconds(250);

    private readonly IDeviceCatalog catalog;
    private readonly SettingsStore settings;
    private readonly MessageQueue? messages;
    private readonly object gate = new();
    private readonly Dictionary<string, string> knownNames = new(StringComparer.Ordinal);
    private readonly ITimer debounceTimer;
    private ResolvedDevices current;
    private bool hadVirtualMic;
    private string? lastSpeakerFallbackMessage;
    private string? lastMicFallbackMessage;
    private bool started;
    private bool disposed;

    public DeviceWatcher(
        IDeviceCatalog catalog,
        SettingsStore settings,
        TimeProvider time,
        MessageQueue? messages = null)
    {
        this.catalog = catalog;
        this.settings = settings;
        this.messages = messages;
        debounceTimer = time.CreateTimer(OnDebounceElapsed, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        current = DeviceSelection.Resolve(DeviceCatalogSnapshot.Empty, settings.Current);
    }

    /// <summary>Raised whenever the resolved devices or catalog snapshot changes (may fire on a background thread).</summary>
    public event EventHandler<ResolvedDevices>? Changed;

    public ResolvedDevices Current
    {
        get
        {
            lock (gate)
            {
                return current;
            }
        }
    }

    public DeviceCatalogSnapshot Snapshot { get; private set; } = DeviceCatalogSnapshot.Empty;

    public void Start()
    {
        lock (gate)
        {
            if (disposed || started)
            {
                return;
            }

            started = true;
            catalog.Changed += OnCatalogChanged;
            settings.Changed += OnSettingsChanged;
        }

        RefreshNow();
    }

    /// <summary>Forces an immediate refresh (e.g. on Save in Change devices or after stream invalidation).</summary>
    public ResolvedDevices RefreshNow()
    {
        ResolvedDevices resolved;
        List<string> notifications = [];
        var changed = false;

        lock (gate)
        {
            if (disposed)
            {
                return current;
            }

            var snapshot = catalog.Refresh();
            Snapshot = snapshot;
            RememberNames(snapshot);

            resolved = DeviceSelection.Resolve(snapshot, settings.Current, knownNames, hadVirtualMic);
            if (resolved.VirtualMic is not null)
            {
                hadVirtualMic = true;
            }

            if (resolved.SpeakerFallbackMessage is { } spMsg)
            {
                if (spMsg != lastSpeakerFallbackMessage)
                {
                    lastSpeakerFallbackMessage = spMsg;
                    notifications.Add(spMsg);
                }
            }
            else
            {
                lastSpeakerFallbackMessage = null;
            }

            if (resolved.MicFallbackMessage is { } micMsg)
            {
                if (micMsg != lastMicFallbackMessage)
                {
                    lastMicFallbackMessage = micMsg;
                    notifications.Add(micMsg);
                }
            }
            else
            {
                lastMicFallbackMessage = null;
            }

            if (!SameResolved(current, resolved))
            {
                current = resolved;
                changed = true;
            }
            else
            {
                current = resolved;
            }
        }

        foreach (var note in notifications)
        {
            messages?.ShowInfo(note);
        }

        if (changed)
        {
            Changed?.Invoke(this, resolved);
        }

        return resolved;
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
                catalog.Changed -= OnCatalogChanged;
                settings.Changed -= OnSettingsChanged;
            }
        }

        debounceTimer.Dispose();
    }

    private void OnCatalogChanged(object? sender, DeviceChangeKind kind)
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            debounceTimer.Change(DebounceDelay, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        if (e.OldSettings.SpeakerDeviceId != e.NewSettings.SpeakerDeviceId
            || e.OldSettings.MicDeviceId != e.NewSettings.MicDeviceId
            || e.OldSettings.VirtualMicDeviceId != e.NewSettings.VirtualMicDeviceId)
        {
            RefreshNow();
        }
    }

    private void OnDebounceElapsed(object? state) => RefreshNow();

    private void RememberNames(DeviceCatalogSnapshot snapshot)
    {
        foreach (var device in snapshot.Outputs)
        {
            knownNames[device.Id] = device.Name;
        }

        foreach (var device in snapshot.Inputs)
        {
            knownNames[device.Id] = device.Name;
        }
    }

    private static bool SameResolved(ResolvedDevices a, ResolvedDevices b) =>
        a.Speaker?.Id == b.Speaker?.Id
        && a.Mic?.Id == b.Mic?.Id
        && a.VirtualMic?.Id == b.VirtualMic?.Id
        && a.StatusState == b.StatusState
        && a.VirtualMicOutputName == b.VirtualMicOutputName
        && a.SpeakerChoices.Count == b.SpeakerChoices.Count;
}
