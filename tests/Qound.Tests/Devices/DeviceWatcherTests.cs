using Microsoft.Extensions.Time.Testing;
using Qound.Core.Devices;
using Qound.Core.Presentation;
using Qound.Core.Settings;

namespace Qound.Tests.Devices;

public sealed class DeviceWatcherTests : IDisposable
{
    private readonly string tempDir = Path.Combine(Path.GetTempPath(), "qound-dw-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider time = new();

    private static readonly AudioDevice DefaultSpeaker = new("sp-def", "Speakers (Realtek)", DeviceFlow.Output);
    private static readonly AudioDevice AltDefaultSpeaker = new("sp-alt", "Monitor Audio", DeviceFlow.Output);
    private static readonly AudioDevice Headset = new("sp-usb", "USB Headset", DeviceFlow.Output);
    private static readonly AudioDevice CableIn = new("vb-in", VirtualMicFinder.VbCableExactName, DeviceFlow.Output, VirtualMicFinder.VbCableInterfaceName, "CABLE Input");
    private static readonly AudioDevice DefaultMic = new("mic-def", "Desktop Mic", DeviceFlow.Input);
    private static readonly AudioDevice CableOut = new("vb-out", VirtualMicFinder.VbCableOutputExactName, DeviceFlow.Input, VirtualMicFinder.VbCableInterfaceName, "CABLE Output");

    public void Dispose()
    {
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Unplugged_speaker_switches_to_default_with_message_and_returns_when_replugged()
    {
        var catalog = new FakeCatalog(new DeviceCatalogSnapshot([DefaultSpeaker, Headset, CableIn], [DefaultMic, CableOut], DefaultSpeaker, DefaultMic));
        var settings = new SettingsStore(tempDir);
        settings.Update(s => s with { SpeakerDeviceId = Headset.Id });
        using var messages = new MessageQueue(time);
        using var watcher = new DeviceWatcher(catalog, settings, time, messages);

        watcher.Start();
        Assert.Equal(Headset, watcher.Current.Speaker);

        // Unplug headset
        catalog.Set(new DeviceCatalogSnapshot([DefaultSpeaker, CableIn], [DefaultMic, CableOut], DefaultSpeaker, DefaultMic));
        catalog.Raise(DeviceChangeKind.Removed);
        time.Advance(DeviceWatcher.DebounceDelay);

        Assert.Equal(DefaultSpeaker, watcher.Current.Speaker);
        Assert.Equal("USB Headset disconnected. Using Speakers (Realtek) for now.", messages.Current?.Text);

        // Plug headset back in
        catalog.Set(new DeviceCatalogSnapshot([DefaultSpeaker, Headset, CableIn], [DefaultMic, CableOut], DefaultSpeaker, DefaultMic));
        catalog.Raise(DeviceChangeKind.Added);
        time.Advance(DeviceWatcher.DebounceDelay);

        Assert.Equal(Headset, watcher.Current.Speaker);
    }

    [Fact]
    public void Unplugged_virtual_mic_plays_speaker_only_and_returning_virtual_mic_is_picked_up()
    {
        var catalog = new FakeCatalog(new DeviceCatalogSnapshot([DefaultSpeaker, CableIn], [DefaultMic, CableOut], DefaultSpeaker, DefaultMic));
        var settings = new SettingsStore(tempDir);
        using var watcher = new DeviceWatcher(catalog, settings, time);

        watcher.Start();
        Assert.Equal(CableIn, watcher.Current.VirtualMic);
        Assert.Equal(StatusCardState.Ready, watcher.Current.StatusState);

        catalog.Set(new DeviceCatalogSnapshot([DefaultSpeaker], [DefaultMic], DefaultSpeaker, DefaultMic));
        catalog.Raise(DeviceChangeKind.StateChanged);
        time.Advance(DeviceWatcher.DebounceDelay);

        Assert.Null(watcher.Current.VirtualMic);
        Assert.Equal(DefaultSpeaker, watcher.Current.Speaker);
        Assert.Equal(StatusCardState.VirtualMicNotFound, watcher.Current.StatusState);

        catalog.Set(new DeviceCatalogSnapshot([DefaultSpeaker, CableIn], [DefaultMic, CableOut], DefaultSpeaker, DefaultMic));
        catalog.Raise(DeviceChangeKind.StateChanged);
        time.Advance(DeviceWatcher.DebounceDelay);

        Assert.Equal(CableIn, watcher.Current.VirtualMic);
        Assert.Equal(StatusCardState.Ready, watcher.Current.StatusState);
    }

    [Fact]
    public void Windows_default_change_is_followed_and_notification_storms_debounce_to_one_refresh()
    {
        var catalog = new FakeCatalog(new DeviceCatalogSnapshot([DefaultSpeaker, AltDefaultSpeaker], [DefaultMic], DefaultSpeaker, DefaultMic));
        var settings = new SettingsStore(tempDir);
        using var watcher = new DeviceWatcher(catalog, settings, time);

        watcher.Start();
        var refreshesBefore = catalog.RefreshCount;

        catalog.Set(new DeviceCatalogSnapshot([DefaultSpeaker, AltDefaultSpeaker], [DefaultMic], AltDefaultSpeaker, DefaultMic));
        for (var i = 0; i < 5; i++)
        {
            catalog.Raise(DeviceChangeKind.DefaultChanged);
            time.Advance(TimeSpan.FromMilliseconds(50));
        }

        Assert.Equal(refreshesBefore, catalog.RefreshCount);

        time.Advance(DeviceWatcher.DebounceDelay);

        Assert.Equal(refreshesBefore + 1, catalog.RefreshCount);
        Assert.Equal(AltDefaultSpeaker, watcher.Current.Speaker);
    }

    private sealed class FakeCatalog(DeviceCatalogSnapshot initial) : IDeviceCatalog
    {
        private DeviceCatalogSnapshot snapshot = initial;

        public int RefreshCount { get; private set; }

        public IReadOnlyList<AudioDevice> Outputs => snapshot.Outputs;

        public IReadOnlyList<AudioDevice> Inputs => snapshot.Inputs;

        public AudioDevice? DefaultOutput => snapshot.DefaultOutput;

        public AudioDevice? DefaultInput => snapshot.DefaultInput;

        public event EventHandler<DeviceChangeKind>? Changed;

        public void Set(DeviceCatalogSnapshot next) => snapshot = next;

        public void Raise(DeviceChangeKind kind) => Changed?.Invoke(this, kind);

        public DeviceCatalogSnapshot Refresh()
        {
            RefreshCount++;
            return snapshot;
        }

        public void Dispose()
        {
        }
    }
}
