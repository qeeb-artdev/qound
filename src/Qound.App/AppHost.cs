using System.IO;
using System.Reflection;
using System.Windows;
using Qound.App.Services;
using Qound.App.Shell;
using Qound.Core.Audio.Devices;
using Qound.Core.Logging;
using Qound.Core.Presentation;
using Qound.Core.Settings;
using Qound.Core.Storage;

namespace Qound.App;

/// <summary>
/// The composition root: creates Qound's parts by hand (no DI container), loads settings and opens the main window.
/// Audio is not started yet; the startup only reads the device list to fill the status card.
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
    }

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
        var statusState = cableInputFound ? StatusCardState.Ready : StatusCardState.NoVirtualMic;
        var shell = new ShellViewModel(Messages, ui, StatusCardText.For(statusState, Settings.Current.NoiseCancellation));

        var bounds = WindowPlacement.Fit(Settings.Current.WindowBounds, ScreenWorkAreas.Get());
        var window = new MainWindow(shell, bounds);
        window.BoundsToSave += SaveWindowBounds;
        Application.Current.MainWindow = window;
        window.Show();
    }

    public void Dispose()
    {
        Log.Info("Qound closed.");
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
}
