using System.IO;
using System.Reflection;
using System.Windows;
using Qound.App.Library;
using Qound.App.Services;
using Qound.App.Shell;
using Qound.Core.Audio;
using Qound.Core.Audio.Devices;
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

        ConfirmDialogBridge? confirmBridge = null;
        var libraryPage = new LibraryViewModel(
            presenter,
            ui,
            (title, message, confirmLabel, onConfirm) => confirmBridge?.Show(title, message, confirmLabel, onConfirm),
            ex => Log.Error("Adding sounds failed.", ex));

        var statusState = cableInputFound ? StatusCardState.Ready : StatusCardState.NoVirtualMic;
        var shell = new ShellViewModel(Messages, ui, StatusCardText.For(statusState, Settings.Current.NoiseCancellation), libraryPage);
        confirmBridge = new ConfirmDialogBridge(shell);

        var bounds = WindowPlacement.Fit(Settings.Current.WindowBounds, ScreenWorkAreas.Get());
        var window = new MainWindow(shell, bounds);
        window.BoundsToSave += SaveWindowBounds;
        Application.Current.MainWindow = window;
        window.Show();
    }

    public void Dispose()
    {
        Log.Info("Qound closed.");
        Player?.Dispose();
        Messages.Dispose();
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

    private sealed class ConfirmDialogBridge(ShellViewModel shell)
    {
        public void Show(string title, string message, string confirmLabel, Action onConfirm) =>
            shell.ShowConfirm(title, message, confirmLabel, onConfirm);
    }
}
