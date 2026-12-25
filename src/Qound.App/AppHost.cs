using System.IO;
using System.Reflection;
using System.Windows;
using Qound.App.Dialogs;
using Qound.App.Hotkeys;
using Qound.App.Library;
using Qound.App.Mixer;
using Qound.App.Services;
using Qound.App.Shell;
using Qound.Core.Audio;
using Qound.Core.Audio.Wasapi;
using Qound.Core.Devices;
using Qound.Core.Hotkeys;
using Qound.Core.Library;
using Qound.Core.Logging;
using Qound.Core.Presentation;
using Qound.Core.Settings;
using Qound.Core.Storage;

namespace Qound.App;

/// <summary>
/// The composition root: creates Qound's parts by hand (no DI container), loads settings and the library, watches
/// Windows audio devices, starts the clip player and hotkeys, and opens the main window.
/// </summary>
internal sealed class AppHost : IDisposable
{
    private readonly TimeProvider time = TimeProvider.System;
    private readonly object deviceApplyGate = new();
    private MMDeviceCatalog? deviceCatalog;
    private DeviceWatcher? deviceWatcher;
    private Win32HotkeyRegistrar? hotkeyRegistrar;
    private HotkeyService? hotkeyService;
    private MixerPresenter? mixerPresenter;
    private MainWindow? mainWindow;
    private ShellViewModel? shell;
    private UiDispatcher? ui;
    private string? activeSpeakerId;
    private string? activeVirtualMicId;
    private volatile bool disposed;

    public AppHost()
    {
        Log = new FileLog(AppPaths.LogsFolder, time);
        Settings = SettingsStore.CreateDefault(time);
        Messages = new MessageQueue(time);
        Library = ClipLibrary.CreateDefault();
    }

    public ClipLibrary Library { get; }

    /// <summary>The clip player.</summary>
    public ClipPlayer? Player { get; private set; }

    public FileLog Log { get; }

    public SettingsStore Settings { get; }

    public MessageQueue Messages { get; }

    public void Start()
    {
        Log.DeleteOldFiles();
        var settingsState = LoadSettings();

        ui = new UiDispatcher(Application.Current.Dispatcher);
        deviceCatalog = new MMDeviceCatalog();
        deviceWatcher = new DeviceWatcher(deviceCatalog, Settings, time, Messages);
        deviceWatcher.Start();
        var resolved = deviceWatcher.Current;

        Log.Info($"Qound {Version()} started. Settings {settingsState}. Outputs {deviceWatcher.Snapshot.Outputs.Count}, Inputs {deviceWatcher.Snapshot.Inputs.Count}. Virtual mic: {(resolved.VirtualMic?.Name ?? "none")}.");

        Player = StartPlayer(resolved);
        Library.Removing += (_, e) => Player?.StopClip(e.Clip.Id);
        var presenter = new LibraryPresenter(
            Library,
            Messages,
            Player is { } player ? player.Play : null,
            Player is { } stopPlayer ? stopPlayer.StopAll : null,
            Player is { } clipPlayer ? clipPlayer.StopClip : null);
        LoadLibrary(presenter);

        hotkeyRegistrar = new Win32HotkeyRegistrar(Application.Current.Dispatcher);
        var hotkeyRegistry = new HotkeyRegistry(Library, Settings);
        var hotkeyActions = new AppHotkeyActions(ui, presenter, ShowMainWindow);
        hotkeyService = new HotkeyService(Library, Settings, hotkeyRegistrar, Messages, hotkeyActions);

        ShellDialogBridge? dialogBridge = null;
        var libraryPage = new LibraryViewModel(
            presenter,
            Settings,
            Messages,
            hotkeyService,
            ui,
            (title, message, confirmLabel, onConfirm) => dialogBridge?.ShowConfirm(title, message, confirmLabel, onConfirm),
            tile => dialogBridge?.ShowSetHotkey(tile),
            ex => Log.Error("Library action failed.", ex));

        mixerPresenter = new MixerPresenter(
            Settings,
            Messages,
            time,
            Player is { } chimePlayer ? () => chimePlayer.PlayGenerated(() => new TestChime(), "Test") : null,
            Player is { } spPeak ? spPeak.TakeSpeakerPeak : null,
            Player is { } vmPeak ? vmPeak.TakeVirtualMicPeak : null,
            null);
        var mixerPage = new MixerViewModel(mixerPresenter, ui, () => dialogBridge?.ShowChangeDevices());

        shell = new ShellViewModel(
            Messages,
            ui,
            StatusCardText.For(resolved.StatusState, Settings.Current.NoiseCancellation, resolved.VirtualMicOutputName),
            libraryPage,
            mixerPage,
            Settings.Current.HotkeysOn);

        Settings.Changed += (_, e) => ui.Post(() =>
        {
            shell.AreHotkeysOff = !e.NewSettings.HotkeysOn;
            UpdateStatusCard(deviceWatcher.Current);
        });
        deviceWatcher.Changed += (_, next) =>
        {
            _ = Task.Run(() => ApplyDevices(next, forceSpeaker: false, forceVirtualMic: false));
            ui.Post(() => UpdateStatusCard(next));
        };

        dialogBridge = new ShellDialogBridge(shell, Settings, Messages, presenter, hotkeyRegistry, hotkeyRegistrar, hotkeyService, deviceWatcher, Log);
        hotkeyService.Start();

        var bounds = WindowPlacement.Fit(Settings.Current.WindowBounds, ScreenWorkAreas.Get());
        mainWindow = new MainWindow(shell, bounds);
        mainWindow.BoundsToSave += SaveWindowBounds;
        Application.Current.MainWindow = mainWindow;
        mainWindow.Show();
    }

    public void Dispose()
    {
        disposed = true;
        Log.Info("Qound closed.");
        try
        {
            Settings.Flush();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Pending settings could not be flushed on exit.", ex);
        }

        mixerPresenter?.Dispose();
        hotkeyService?.Dispose();
        hotkeyRegistrar?.Dispose();
        deviceWatcher?.Dispose();
        deviceCatalog?.Dispose();
        Player?.Dispose();
        Settings.Dispose();
        Messages.Dispose();
    }

    private void UpdateStatusCard(ResolvedDevices resolved)
    {
        if (shell is null)
        {
            return;
        }

        shell.StatusCard.Text = StatusCardText.For(
            resolved.StatusState,
            Settings.Current.NoiseCancellation,
            resolved.VirtualMicOutputName);
    }

    private void ShowMainWindow()
    {
        if (mainWindow is null)
        {
            return;
        }

        if (!mainWindow.IsVisible)
        {
            mainWindow.Show();
        }

        if (mainWindow.WindowState == WindowState.Minimized)
        {
            mainWindow.WindowState = WindowState.Normal;
        }

        mainWindow.Topmost = true;
        mainWindow.Topmost = false;
        mainWindow.Activate();
        mainWindow.Focus();
    }

    private string LoadSettings()
    {
        try
        {
            var result = Settings.Load();
            if (result.Message is { } message)
            {
                Messages.ShowError(message);
                return "reset";
            }

            return "loaded";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Settings could not be read; using the defaults.", ex);
            return "unreadable";
        }
    }

    private ClipPlayer StartPlayer(ResolvedDevices initial)
    {
        var player = new ClipPlayer(new WasapiRendererFactory(), new NAudioClipLoader())
        {
            PlayingClipRule = Settings.Current.PlayingClipRule,
            PersonalVolume = Settings.Current.PersonalVolume / 100f,
            OthersVolume = Settings.Current.OthersVolume / 100f,
        };
        player.Start(null, null);
        Player = player;
        ApplyDevices(initial, forceSpeaker: true, forceVirtualMic: true);

        player.SpeakerInvalidated += (_, _) => QueueReopen(speaker: true, virtualMic: false);
        player.VirtualMicInvalidated += (_, _) => QueueReopen(speaker: false, virtualMic: true);
        Settings.Changed += (_, e) =>
        {
            player.PlayingClipRule = e.NewSettings.PlayingClipRule;
            player.PersonalVolume = e.NewSettings.PersonalVolume / 100f;
            player.OthersVolume = e.NewSettings.OthersVolume / 100f;
        };

        return player;
    }

    private void QueueReopen(bool speaker, bool virtualMic)
    {
        if (disposed || deviceWatcher is null)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            await Task.Delay(300).ConfigureAwait(false);
            if (disposed)
            {
                return;
            }

            var resolved = deviceWatcher.RefreshNow();
            ApplyDevices(resolved, forceSpeaker: speaker, forceVirtualMic: virtualMic);
            ui?.Post(() => UpdateStatusCard(resolved));
        });
    }

    private void ApplyDevices(ResolvedDevices resolved, bool forceSpeaker, bool forceVirtualMic)
    {
        var player = Player;
        if (disposed || player is null)
        {
            return;
        }

        lock (deviceApplyGate)
        {
            var targetSpeakerId = resolved.Speaker?.Id;
            if (forceSpeaker || targetSpeakerId != activeSpeakerId)
            {
                try
                {
                    player.UseSpeaker(resolved.Speaker);
                    activeSpeakerId = targetSpeakerId;
                }
                catch (Exception ex)
                {
                    Log.Error($"Could not open speaker '{resolved.Speaker?.Name ?? "none"}'.", ex);
                    activeSpeakerId = null;
                    try
                    {
                        player.UseSpeaker(null);
                    }
                    catch
                    {
                        // Best-effort cleanup.
                    }
                }
            }

            var targetVirtualId = resolved.VirtualMic?.Id;
            if (forceVirtualMic || targetVirtualId != activeVirtualMicId)
            {
                try
                {
                    player.UseVirtualMic(resolved.VirtualMic);
                    activeVirtualMicId = targetVirtualId;
                }
                catch (Exception ex)
                {
                    Log.Error($"Could not open virtual mic '{resolved.VirtualMic?.Name ?? "none"}'.", ex);
                    activeVirtualMicId = null;
                    try
                    {
                        player.UseVirtualMic(null);
                    }
                    catch
                    {
                        // Best-effort cleanup.
                    }
                }
            }
        }
    }

    /// <summary>
    /// Loads library.json (a rebuilt library shows its message), then fills in unknown lengths in the background.
    /// </summary>
    private void LoadLibrary(LibraryPresenter presenter)
    {
        try
        {
            var result = Library.Load();
            presenter.ShowLoadMessage(result);
            Log.Info($"Library {(result.WasRebuilt ? "rebuilt" : "loaded")}: {result.Clips.Count} clips.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("The library could not be read.", ex);
            return;
        }

        _ = Library.ProbeUnknownAsync().ContinueWith(
            task => Log.Error("Probing clips failed.", task.Exception),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    private void SaveWindowBounds(object? sender, WindowBounds bounds)
    {
        try
        {
            Settings.Update(s => s with { WindowBounds = bounds });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("The window size and position could not be saved.", ex);
        }
    }

    private static string Version() =>
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "unknown";

    private sealed class AppHotkeyActions(UiDispatcher ui, LibraryPresenter presenter, Action showWindow) : IHotkeyActions
    {
        public void PlayClip(Guid clipId) => ui.Post(() => presenter.Play(clipId));

        public void StopAll() => ui.Post(presenter.StopAll);

        public void OpenQound() => ui.Post(showWindow);
    }

    private sealed class ShellDialogBridge(
        ShellViewModel shell,
        SettingsStore settings,
        MessageQueue messages,
        LibraryPresenter presenter,
        HotkeyRegistry registry,
        IHotkeyRegistrar registrar,
        HotkeyService hotkeys,
        DeviceWatcher watcher,
        FileLog log)
    {
        public void ShowConfirm(string title, string message, string confirmLabel, Action onConfirm) =>
            shell.ShowConfirm(title, message, confirmLabel, onConfirm);

        public void ShowSetHotkey(ClipTileViewModel tile)
        {
            KeyChord? initial = KeyChord.TryParse(tile.Clip.Hotkey, out var parsed) ? parsed : null;
            var initialConflicted = hotkeys.ConflictedClipIds.Contains(tile.Id);
            hotkeys.BeginCapture();
            var model = new HotkeyDialogModel(
                HotkeyOwner.ForClip(tile.Id, tile.Name),
                initial,
                registry,
                registrar,
                initialConflicted);
            var dialog = new HotkeyDialogViewModel(
                tile.Name,
                model,
                chord => presenter.SetHotkey(tile.Id, chord?.ToString()),
                () =>
                {
                    shell.CloseDialog();
                    hotkeys.EndCapture();
                });
            shell.ShowDialog(dialog);
        }

        public void ShowChangeDevices()
        {
            var snapshot = watcher.RefreshNow();
            var dialog = new DevicesDialogViewModel(
                watcher.Snapshot,
                settings.Current,
                (speakerId, micId, virtualMicId) =>
                {
                    try
                    {
                        settings.Update(s => s with
                        {
                            SpeakerDeviceId = speakerId,
                            MicDeviceId = micId,
                            VirtualMicDeviceId = virtualMicId,
                        });
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        messages.ShowError(StorageMessages.NotSaved);
                        log.Error("Could not save device selection.", ex);
                    }
                },
                shell.CloseDialog);
            shell.ShowDialog(dialog);
        }
    }
}
