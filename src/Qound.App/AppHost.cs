using System.IO;
using System.Reflection;
using System.Windows;
using Qound.App.Hotkeys;
using Qound.App.Library;
using Qound.App.Services;
using Qound.App.Shell;
using Qound.Core.Audio;
using Qound.Core.Audio.Devices;
using Qound.Core.Hotkeys;
using Qound.Core.Library;
using Qound.Core.Logging;
using Qound.Core.Presentation;
using Qound.Core.Settings;
using Qound.Core.Storage;

namespace Qound.App;

/// <summary>
/// The composition root: creates Qound's parts by hand (no DI container), loads settings and the library, starts the
/// clip player and opens the main window. If no speaker can be opened, Qound still opens and says so on a click.
/// </summary>
internal sealed class AppHost : IDisposable
{
    private readonly TimeProvider time = TimeProvider.System;
    private readonly IAudioDeviceList devices = new WasapiDeviceList();
    private Win32HotkeyRegistrar? hotkeyRegistrar;
    private HotkeyService? hotkeyService;
    private MainWindow? mainWindow;

    public AppHost()
    {
        Log = new FileLog(AppPaths.LogsFolder, time);
        Settings = SettingsStore.CreateDefault();
        Messages = new MessageQueue(time);
        Library = ClipLibrary.CreateDefault();
    }

    public ClipLibrary Library { get; }

    /// <summary>The clip player, or null when no speaker could be opened.</summary>
    public ClipPlayer? Player { get; private set; }

    public FileLog Log { get; }

    public SettingsStore Settings { get; }

    public MessageQueue Messages { get; }

    public void Start()
    {
        Log.DeleteOldFiles();
        var settingsState = LoadSettings();
        var cableInputFound = FindCableInput(out var playbackDeviceCount);
        Log.Info($"Qound {Version()} started. Settings {settingsState}. Playback devices {playbackDeviceCount}. CABLE Input {(cableInputFound ? "found" : "not found")}.");

        var ui = new UiDispatcher(Application.Current.Dispatcher);
        Player = StartPlayer();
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

        var statusState = cableInputFound ? StatusCardState.Ready : StatusCardState.NoVirtualMic;
        var shell = new ShellViewModel(
            Messages,
            ui,
            StatusCardText.For(statusState, Settings.Current.NoiseCancellation),
            libraryPage,
            Settings.Current.HotkeysOn);
        Settings.Changed += (_, e) => ui.Post(() => shell.AreHotkeysOff = !e.NewSettings.HotkeysOn);
        dialogBridge = new ShellDialogBridge(shell, presenter, hotkeyRegistry, hotkeyRegistrar, hotkeyService);

        hotkeyService.Start();

        var bounds = WindowPlacement.Fit(Settings.Current.WindowBounds, ScreenWorkAreas.Get());
        mainWindow = new MainWindow(shell, bounds);
        mainWindow.BoundsToSave += SaveWindowBounds;
        Application.Current.MainWindow = mainWindow;
        mainWindow.Show();
    }

    public void Dispose()
    {
        Log.Info("Qound closed.");
        hotkeyService?.Dispose();
        hotkeyRegistrar?.Dispose();
        Player?.Dispose();
        Messages.Dispose();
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
                // An error, so it stays until closed: the user's settings were lost.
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

    /// <summary>Opens the Speaker and CABLE Input and keeps them open. Null, with the error logged, if that fails.</summary>
    private ClipPlayer? StartPlayer()
    {
        var player = new ClipPlayer(new WasapiOutputFactory(), new NAudioClipLoader())
        {
            PlayingClipRule = Settings.Current.PlayingClipRule,
        };
        try
        {
            player.Start();
        }
        catch (Exception ex)
        {
            Log.Error("No speaker could be opened; clips won't play.", ex);
            player.Dispose();
            return null;
        }

        Settings.Changed += (_, e) => player.PlayingClipRule = e.NewSettings.PlayingClipRule;
        return player;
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

    private bool FindCableInput(out int playbackDeviceCount)
    {
        try
        {
            var list = devices.PlaybackDevices();
            playbackDeviceCount = list.Count;
            return VirtualCable.FindCableInput(list) is not null;
        }
        catch (Exception ex)
        {
            Log.Error("The playback device list could not be read.", ex);
            playbackDeviceCount = 0;
            return false;
        }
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
        LibraryPresenter presenter,
        HotkeyRegistry registry,
        IHotkeyRegistrar registrar,
        HotkeyService hotkeys)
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
    }
}
