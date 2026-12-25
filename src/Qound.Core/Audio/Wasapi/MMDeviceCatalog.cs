using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NAudio.CoreAudioApi;
using Qound.Core.Devices;

namespace Qound.Core.Audio.Wasapi;

/// <summary>
/// Live Windows audio device catalog backed by <see cref="MMDeviceEnumerator"/> and
/// <see cref="MMDeviceNotificationClient"/>. Notification callbacks only queue onto the thread pool and never
/// re-enter the enumerator on the Windows audio worker thread.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class MMDeviceCatalog : IDeviceCatalog
{
    private readonly MMDeviceEnumerator enumerator;
    private readonly MMDeviceNotificationClient notifications;
    private readonly object gate = new();
    private DeviceCatalogSnapshot snapshot = DeviceCatalogSnapshot.Empty;
    private bool disposed;

    public MMDeviceCatalog()
    {
        enumerator = new MMDeviceEnumerator();
        notifications = enumerator.CreateNotificationClient(useSynchronizationContext: false);
        notifications.DeviceAdded += (_, _) => QueueChanged(DeviceChangeKind.Added);
        notifications.DeviceRemoved += (_, _) => QueueChanged(DeviceChangeKind.Removed);
        notifications.DeviceStateChanged += (_, _) => QueueChanged(DeviceChangeKind.StateChanged);
        notifications.DefaultDeviceChanged += (_, e) =>
        {
            if (e.Role == Role.Multimedia)
            {
                QueueChanged(DeviceChangeKind.DefaultChanged);
            }
        };
        notifications.PropertyValueChanged += (_, e) =>
        {
            if (e.PropertyKey.Equals(PropertyKeys.PKEY_Device_FriendlyName)
                || e.PropertyKey.Equals(PropertyKeys.PKEY_AudioEngine_DeviceFormat))
            {
                QueueChanged(DeviceChangeKind.PropertyChanged);
            }
        };
        Refresh();
    }

    public event EventHandler<DeviceChangeKind>? Changed;

    public IReadOnlyList<AudioDevice> Outputs => CurrentSnapshot.Outputs;

    public IReadOnlyList<AudioDevice> Inputs => CurrentSnapshot.Inputs;

    public AudioDevice? DefaultOutput => CurrentSnapshot.DefaultOutput;

    public AudioDevice? DefaultInput => CurrentSnapshot.DefaultInput;

    private DeviceCatalogSnapshot CurrentSnapshot
    {
        get
        {
            lock (gate)
            {
                return snapshot;
            }
        }
    }

    public DeviceCatalogSnapshot Refresh()
    {
        lock (gate)
        {
            if (disposed)
            {
                return snapshot;
            }

            var outputs = ReadEndpoints(DataFlow.Render, DeviceFlow.Output);
            var inputs = ReadEndpoints(DataFlow.Capture, DeviceFlow.Input);
            var defaultOutId = TryGetDefaultId(DataFlow.Render);
            var defaultInId = TryGetDefaultId(DataFlow.Capture);

            var defaultOut = defaultOutId is null ? null : outputs.FirstOrDefault(d => d.Id == defaultOutId);
            var defaultIn = defaultInId is null ? null : inputs.FirstOrDefault(d => d.Id == defaultInId);

            snapshot = new DeviceCatalogSnapshot(outputs, inputs, defaultOut, defaultIn);
            return snapshot;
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
            notifications.Dispose();
            enumerator.Dispose();
        }
    }

    private void QueueChanged(DeviceChangeKind kind)
    {
        if (disposed)
        {
            return;
        }

        // Never call MMDeviceEnumerator inside a COM notification callback (deadlock risk).
        ThreadPool.QueueUserWorkItem(_ =>
        {
            if (!disposed)
            {
                Changed?.Invoke(this, kind);
            }
        });
    }

    private List<AudioDevice> ReadEndpoints(DataFlow dataFlow, DeviceFlow flow)
    {
        var list = new List<AudioDevice>();
        try
        {
            foreach (var device in enumerator.EnumerateAudioEndPoints(dataFlow, DeviceState.Active))
            {
                using (device)
                {
                    var name = SafeRead(() => device.FriendlyName);
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        continue;
                    }

                    var interfaceName = SafeRead(() => device.DeviceFriendlyName);
                    var desc = SafeRead(() => ReadProperty(device, PropertyKeys.PKEY_Device_DeviceDesc));
                    list.Add(new AudioDevice(device.ID, name, flow, interfaceName, desc));
                }
            }
        }
        catch (COMException)
        {
            // No audio service or no endpoints.
        }

        return list;
    }

    private string? TryGetDefaultId(DataFlow dataFlow)
    {
        try
        {
            using var device = enumerator.GetDefaultAudioEndpoint(dataFlow, Role.Multimedia);
            return device.ID;
        }
        catch (COMException)
        {
            return null;
        }
    }

    private static string ReadProperty(MMDevice device, PropertyKey key)
    {
        var store = device.Properties;
        return store.Contains(key) ? store[key].Value?.ToString() ?? "" : "";
    }

    private static string SafeRead(Func<string?> getter)
    {
        try
        {
            return getter() ?? "";
        }
        catch
        {
            return "";
        }
    }
}
