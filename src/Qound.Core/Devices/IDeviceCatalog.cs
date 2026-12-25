namespace Qound.Core.Devices;

public enum DeviceChangeKind
{
    Added,
    Removed,
    DefaultChanged,
    StateChanged,
    PropertyChanged,
}

/// <summary>Immutable snapshot of currently active Windows audio devices and defaults.</summary>
public sealed record DeviceCatalogSnapshot(
    IReadOnlyList<AudioDevice> Outputs,
    IReadOnlyList<AudioDevice> Inputs,
    AudioDevice? DefaultOutput,
    AudioDevice? DefaultInput)
{
    public static DeviceCatalogSnapshot Empty { get; } = new([], [], null, null);
}

/// <summary>Lists active audio endpoints and notifies on plug/unplug/default changes.</summary>
public interface IDeviceCatalog : IDisposable
{
    IReadOnlyList<AudioDevice> Outputs { get; }

    IReadOnlyList<AudioDevice> Inputs { get; }

    AudioDevice? DefaultOutput { get; }

    AudioDevice? DefaultInput { get; }

    /// <summary>Raised when Windows reports a device change (may fire on a background thread).</summary>
    event EventHandler<DeviceChangeKind>? Changed;

    /// <summary>Refreshes the snapshot from the underlying OS or test fixture.</summary>
    DeviceCatalogSnapshot Refresh();
}
