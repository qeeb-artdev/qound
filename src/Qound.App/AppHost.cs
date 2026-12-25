using System.IO;
using System.Reflection;
using System.Windows;
using Qound.App.Dialogs;
using Qound.App.Hotkeys;
using Qound.App.Library;
using Qound.App.Mixer;
using Qound.App.Services;
using Qound.App.Settings;
using Qound.App.Shell;
using Qound.Core.Audio;
using Qound.Core.Audio.Wasapi;
using Qound.Core.Devices;
using Qound.Core.Hotkeys;
using Qound.Core.Library;
using Qound.Core.Lifecycle;
using Qound.Core.Logging;
using Qound.Core.Presentation;
using Qound.Core.Settings;
using Qound.Core.Storage;
using Qound.Core.Voice;

namespace Qound.App;

/// <summary>
/// The composition root: creates Qound's parts by hand (no DI container), loads settings and the library, watches
/// Windows audio devices, starts the clip player and hotkeys, and opens the main window.
/// </summary>
internal sealed class AppHost : IDisposable
{
    private readonly TimeProvider time = TimeProvider.System;
    private readonly AutoStartSync autoStartSync = new(new RegistryAutoStart());
    private readonly IFullScreenProbe fullScreenProbe = new FullScreenProbe();
    private readonly object deviceApplyGate = new();
    private MMDeviceCatalog? deviceCatalog;
    private DeviceWatcher? deviceWatcher;
    private Win32HotkeyRegistrar? hotkeyRegistrar;
    private HotkeyService? hotkeyService;
    private VoicePipeline? voicePipeline;
    private NoiseModeSwitcher? noiseSwitcher;
    private NoiseTest? noiseTest;
    private bool standardNoiseAvailable;
    private bool highQualityNoiseAvailable;
    private NoiseCancellation effectiveNoiseLevel = NoiseCancellation.Off;
    private ICaptureFactory? captureFactory;
    private MixerPresenter? mixerPresenter;
    private SettingsPresenter? settingsPresenter;
    private SettingsViewModel? settingsPage;
    private TrayIconHost? trayIcon;
    private MainWindow? mainWindow;
    private ShellViewModel? shell;
    private UiDispatcher? ui;
    private IReadOnlySet<NoiseCancellation> unavailableNoiseLevels = new HashSet<NoiseCancellation>();
    private string? activeSpeakerId;
    private string? activeVirtualMicId;
    private string? activeMicId;
    private bool micErrorShown;
    private bool quitting;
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

    public void Start(StartupArgs? startupArgs = null)
    {
        var args = startupArgs ?? new StartupArgs(StartHidden: false);
        Log.DeleteOldFiles();
        var settingsState = LoadSettings();
        SyncAutoStart(Settings.Current.StartWithWindows);

        ui = new UiDispatcher(Application.Current.Dispatcher);
        deviceCatalog = new MMDeviceCatalog();
        deviceWatcher = new DeviceWatcher(deviceCatalog, Settings, time, Messages);
        deviceWatcher.Start();
        var resolved = deviceWatcher.Current;

        Log.Info($"Qound {Version()} started. Settings {settingsState}. Outputs {deviceWatcher.Snapshot.Outputs.Count}, Inputs {deviceWatcher.Snapshot.Inputs.Count}. Virtual mic: {(resolved.VirtualMic?.Name ?? "none")}.");

        captureFactory = new WasapiCaptureFactory();
        voicePipeline = new VoicePipeline();
        voicePipeline.Source.Enabled = Settings.Current.MicVoiceOn;
        voicePipeline.Source.Volume = Settings.Current.MicVoiceVolume / 100f;

        var (rnnoise, rnnoiseLoad) = RnnoiseSuppressor.TryCreate(AppContext.BaseDirectory);
        var (deepFilter, dfLoad) = DeepFilterSuppressor.TryCreate(AppContext.BaseDirectory);
        standardNoiseAvailable = rnnoise is not null;
        highQualityNoiseAvailable = deepFilter is not null;
        if (!standardNoiseAvailable)
        {
            Log.Info($"RNNoise ({rnnoiseLoad.FullPath}) unavailable: {rnnoiseLoad.Status} ({rnnoiseLoad.Error}).");
        }

        if (!highQualityNoiseAvailable)
        {
            Log.Info($"DeepFilterNet ({dfLoad.FullPath}) unavailable: {dfLoad.Status} ({dfLoad.Error}).");
        }

        var noiseResolution = NoiseLevelResolver.Resolve(
            Settings.Current.NoiseCancellation,
            standardNoiseAvailable,
            highQualityNoiseAvailable);
        effectiveNoiseLevel = noiseResolution.EffectiveLevel;
        unavailableNoiseLevels = noiseResolution.UnavailableLevels;
        var watchdog = new CpuWatchdog(time);
        HighQualityFallback? hqFallback = null;
        noiseSwitcher = new NoiseModeSwitcher(
            rnnoise,
            deepFilter,
            effectiveNoiseLevel,
            Settings.Current.NoiseStrength / 100f,
            watchdog,
            () => hqFallback?.Trigger());
        hqFallback = new HighQualityFallback(
            Settings,
            Messages,
            () => standardNoiseAvailable,
            level =>
            {
                effectiveNoiseLevel = level;
                noiseSwitcher.RequestMode(level);
                if (deviceWatcher is not null)
                {
                    ui?.Post(() =>
                    {
                        UpdateStatusCard(deviceWatcher.Current);
                        RefreshTray();
                    });
                }
            });
        voicePipeline.Suppressor = noiseSwitcher.ProcessFrame;
        if (noiseResolution.Message is { } noiseMsg)
        {
            Messages.ShowInfo(noiseMsg);
        }

        Player = StartPlayer(resolved);
        Player.SetVirtualMicDirectInput(voicePipeline.Source);
        ApplyMicCapture(resolved, forceReopen: true);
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
            voicePipeline is { } vp ? vp.TakeMicPeak : null);
        mixerPresenter.SetMicAccessUnavailable(resolved.Mic is null || (resolved.VirtualMic is not null && !voicePipeline.IsRunning));
        mixerPresenter.SetUnavailableNoiseLevels(noiseResolution.UnavailableLevels);
        var mixerPage = new MixerViewModel(mixerPresenter, ui, () => dialogBridge?.ShowChangeDevices());

        settingsPresenter = new SettingsPresenter(Settings, Messages, Library.SoundsFolder);
        settingsPresenter.SetUnavailableNoiseLevels(noiseResolution.UnavailableLevels);
        settingsPresenter.SetMicAccessUnavailable(resolved.Mic is null || (resolved.VirtualMic is not null && !voicePipeline.IsRunning));

        noiseTest = new NoiseTest(
            voicePipeline,
            factory => Player!.PlayGenerated(factory, "Noise test", speakerOnly: true),
            CreateOfflineSuppressor);

        settingsPage = new SettingsViewModel(
            settingsPresenter,
            noiseTest,
            ui,
            () => dialogBridge?.ShowChangeDevices(),
            action => dialogBridge?.ShowSetGlobalHotkey(action),
            Version());
        settingsPage.UpdateDevices(resolved);

        shell = new ShellViewModel(
            Messages,
            ui,
            BuildStatusCard(resolved),
            libraryPage,
            mixerPage,
            settingsPage,
            Settings.Current.HotkeysOn);

        Settings.Changed += (_, e) =>
        {
            if (e.OldSettings.StartWithWindows != e.NewSettings.StartWithWindows)
            {
                SyncAutoStart(e.NewSettings.StartWithWindows);
            }

            if (voicePipeline is not null)
            {
                voicePipeline.Source.Enabled = e.NewSettings.MicVoiceOn;
                voicePipeline.Source.Volume = e.NewSettings.MicVoiceVolume / 100f;
            }

            if (noiseSwitcher is not null)
            {
                var nextNoise = NoiseLevelResolver.Resolve(
                    e.NewSettings.NoiseCancellation,
                    standardNoiseAvailable,
                    highQualityNoiseAvailable);
                effectiveNoiseLevel = nextNoise.EffectiveLevel;
                noiseSwitcher.RequestMode(effectiveNoiseLevel);
                noiseSwitcher.Strength = e.NewSettings.NoiseStrength / 100f;
            }

            ui.Post(() =>
            {
                shell.AreHotkeysOff = !e.NewSettings.HotkeysOn;
                UpdateStatusCard(deviceWatcher.Current);
                RefreshTray();
            });
        };
        deviceWatcher.Changed += (_, next) =>
        {
            _ = Task.Run(() =>
            {
                ApplyDevices(next, forceSpeaker: false, forceVirtualMic: false);
                ApplyMicCapture(next, forceReopen: false);
                settingsPage?.UpdateDevices(next);
                ui.Post(() => UpdateStatusCard(next));
            });
        };

        dialogBridge = new ShellDialogBridge(shell, Settings, Messages, presenter, settingsPresenter, hotkeyRegistry, hotkeyRegistrar, hotkeyService, deviceWatcher, Log);
        hotkeyService.Start();

        trayIcon = new TrayIconHost(
            ShowMainWindow,
            presenter.StopAll,
            ToggleHotkeysFromTray,
            SelectNoiseFromTray,
            Quit);
        RefreshTray();

        var bounds = WindowPlacement.Fit(Settings.Current.WindowBounds, ScreenWorkAreas.Get());
        mainWindow = new MainWindow(shell, bounds);
        mainWindow.BoundsToSave += SaveWindowBounds;
        mainWindow.InterceptClose = OnMainWindowClosing;
        Application.Current.MainWindow = mainWindow;
        if (!args.StartHidden)
        {
            mainWindow.Show();
        }
    }

    /// <summary>Explicit user request (second launch, Open Qound hotkey, or tray) to show and focus the window (Q27).</summary>
    public void RequestShowFromUser() => ui?.Post(ShowMainWindow);

    /// <summary>True when a full-screen game or presentation is active (background events never pop UI, CLAUDE rule 5).</summary>
    public bool IsSomethingFullScreen() => fullScreenProbe.IsSomethingFullScreen();

    private void SyncAutoStart(bool startWithWindows)
    {
        try
        {
            var exePath = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exePath))
            {
                autoStartSync.Apply(startWithWindows, exePath);
            }
        }
        catch (Exception ex)
        {
            Log.Error("Could not update Start with Windows entry.", ex);
        }
    }

    /// <summary>Stops audio, unregisters hotkeys, flushes pending settings, removes the tray icon, and exits.</summary>
    public void Quit()
    {
        if (quitting)
        {
            return;
        }

        quitting = true;
        mainWindow?.SaveCurrentBounds();
        Dispose();
        Application.Current.Shutdown();
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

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

        trayIcon?.Dispose();
        noiseTest?.Dispose();
        settingsPresenter?.Dispose();
        mixerPresenter?.Dispose();
        voicePipeline?.Dispose();
        noiseSwitcher?.Dispose();
        hotkeyService?.Dispose();
        hotkeyRegistrar?.Dispose();
        deviceWatcher?.Dispose();
        deviceCatalog?.Dispose();
        Player?.Dispose();
        Settings.Dispose();
        Messages.Dispose();
    }

    private void RefreshTray() =>
        trayIcon?.Update(TrayMenuModel.Build(Settings.Current.HotkeysOn, effectiveNoiseLevel, unavailableNoiseLevels));

    private void ToggleHotkeysFromTray()
    {
        try
        {
            Settings.Update(s => s with { HotkeysOn = !s.HotkeysOn });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Messages.ShowError(StorageMessages.NotSaved);
        }
    }

    private void SelectNoiseFromTray(NoiseCancellation level)
    {
        if (unavailableNoiseLevels.Contains(level))
        {
            return;
        }

        try
        {
            Settings.Update(s => s with { NoiseCancellation = level });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Messages.ShowError(StorageMessages.NotSaved);
        }
    }

    private bool OnMainWindowClosing()
    {
        if (quitting)
        {
            return false;
        }

        switch (CloseDecision.OnCloseRequested(Settings.Current))
        {
            case CloseRequestAction.Exit:
                Quit();
                return false;
            case CloseRequestAction.HideToTray:
                mainWindow?.Hide();
                return true;
            case CloseRequestAction.ShowCloseDialog:
                shell?.ShowDialog(new CloseToTrayDialogViewModel(OnCloseDialogChoice, () => shell.CloseDialog()));
                return true;
            default:
                return false;
        }
    }

    private void OnCloseDialogChoice(CloseDialogChoice choice, bool dontShowAgain)
    {
        var outcome = CloseDecision.OnCloseDialogChoice(Settings.Current, choice, dontShowAgain);
        if (outcome.UpdatedSettings != Settings.Current)
        {
            try
            {
                Settings.Update(_ => outcome.UpdatedSettings);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Messages.ShowError(StorageMessages.NotSaved);
            }
        }

        if (outcome.ShouldExit)
        {
            Quit();
        }
        else
        {
            mainWindow?.Hide();
        }
    }

    private StatusCardText BuildStatusCard(ResolvedDevices resolved) =>
        StatusCardText.For(
            resolved.StatusState,
            effectiveNoiseLevel,
            resolved.VirtualMicOutputName,
            isLive: resolved.VirtualMic is not null && voicePipeline is { IsRunning: true } && Settings.Current.MicVoiceOn);

    private void UpdateStatusCard(ResolvedDevices resolved)
    {
        if (shell is null)
        {
            return;
        }

        shell.StatusCard.Text = BuildStatusCard(resolved);
    }

    private void ApplyMicCapture(ResolvedDevices resolved, bool forceReopen)
    {
        if (disposed || voicePipeline is null || captureFactory is null)
        {
            return;
        }

        lock (deviceApplyGate)
        {
            // No virtual mic: voice pipeline does not run (nowhere to send it).
            if (resolved.VirtualMic is null)
            {
                voicePipeline.Stop();
                activeMicId = null;
                var noMic = resolved.Mic is null;
                mixerPresenter?.SetMicAccessUnavailable(noMic);
                settingsPresenter?.SetMicAccessUnavailable(noMic);
                return;
            }

            if (resolved.Mic is null)
            {
                voicePipeline.Stop();
                activeMicId = null;
                mixerPresenter?.SetMicAccessUnavailable(true);
                settingsPresenter?.SetMicAccessUnavailable(true);
                if (!micErrorShown)
                {
                    micErrorShown = true;
                    Messages.ShowError(VoiceMessages.MicAccessDenied);
                }

                return;
            }

            if (!forceReopen && resolved.Mic.Id == activeMicId && voicePipeline.IsRunning)
            {
                return;
            }

            try
            {
                var capture = captureFactory.Open(resolved.Mic);
                capture.Invalidated += (_, _) => QueueMicReopen();
                voicePipeline.Start(capture);
                activeMicId = resolved.Mic.Id;
                micErrorShown = false;
                mixerPresenter?.SetMicAccessUnavailable(false);
                settingsPresenter?.SetMicAccessUnavailable(false);
            }
            catch (Exception ex)
            {
                Log.Error($"Could not open mic '{resolved.Mic.Name}'.", ex);
                voicePipeline.Stop();
                activeMicId = null;
                mixerPresenter?.SetMicAccessUnavailable(true);
                settingsPresenter?.SetMicAccessUnavailable(true);
                if (!micErrorShown)
                {
                    micErrorShown = true;
                    Messages.ShowError(VoiceMessages.MicAccessDenied);
                }
            }
        }
    }

    private void QueueMicReopen()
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
            ApplyMicCapture(resolved, forceReopen: true);
            ui?.Post(() => UpdateStatusCard(resolved));
        });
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

    private static INoiseSuppressor? CreateOfflineSuppressor(NoiseCancellation level) => level switch
    {
        NoiseCancellation.Standard => RnnoiseSuppressor.TryCreate(AppContext.BaseDirectory).Suppressor,
        NoiseCancellation.HighQuality => DeepFilterSuppressor.TryCreate(AppContext.BaseDirectory).Suppressor,
        _ => null,
    };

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
        SettingsPresenter settingsPresenter,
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

        public void ShowSetGlobalHotkey(HotkeyAction action)
        {
            var currentText = action switch
            {
                HotkeyAction.StopAll => settings.Current.StopAllKey,
                HotkeyAction.ToggleHotkeys => settings.Current.ToggleHotkeysKey,
                HotkeyAction.OpenQound => settings.Current.OpenQoundKey,
                _ => "",
            };
            KeyChord? initial = KeyChord.TryParse(currentText, out var parsed) ? parsed : null;
            hotkeys.BeginCapture();
            var model = new HotkeyDialogModel(
                HotkeyOwner.ForAction(action),
                initial,
                registry,
                registrar);
            var dialog = new HotkeyDialogViewModel(
                HotkeyMessages.ActionLabel(action),
                model,
                chord => settingsPresenter.SetGlobalHotkey(action, chord?.ToString()),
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
