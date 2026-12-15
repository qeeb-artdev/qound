namespace Qound.Core.Settings;

/// <summary>
/// Every user setting, with the defaults from the behaviour spec's "Defaults" table. Immutable: change a value with
/// <c>settings with { ... }</c> through <see cref="SettingsStore.Update"/>. A field missing from an older file keeps
/// the default written here.
/// </summary>
public sealed record QoundSettings
{
    /// <summary>The settings file format version written by this build.</summary>
    public const int CurrentVersion = 1;

    /// <summary>The format version of the file these settings came from.</summary>
    public int Version { get; init; } = CurrentVersion;

    // Mixer

    /// <summary>Personal (what you hear), 0 to 100%.</summary>
    public int PersonalVolume { get; init; } = 100;

    /// <summary>Others (what listeners hear), 0 to 100%.</summary>
    public int OthersVolume { get; init; } = 100;

    /// <summary>Mic Voice: the real mic is mixed into the Virtual Mic under the clips.</summary>
    public bool MicVoiceOn { get; init; } = true;

    /// <summary>Mic Voice volume, 0 to 100%.</summary>
    public int MicVoiceVolume { get; init; } = 100;

    // Noise

    /// <summary>Noise cancellation for the real mic voice.</summary>
    public NoiseCancellation NoiseCancellation { get; init; } = NoiseCancellation.Standard;

    /// <summary>Noise strength, 0 to 100%: how much processed voice is mixed with the original.</summary>
    public int NoiseStrength { get; init; } = 70;

    // Playback and hotkeys

    /// <summary>What happens when a clip that is playing is pressed again.</summary>
    public PlayingClipRule PlayingClipRule { get; init; } = PlayingClipRule.Restart;

    /// <summary>Clip hotkeys on or off.</summary>
    public bool HotkeysOn { get; init; } = true;

    /// <summary>The Stop all sounds key.</summary>
    public string StopAllKey { get; init; } = "Pause";

    /// <summary>The key that turns hotkeys off and on.</summary>
    public string ToggleHotkeysKey { get; init; } = "Scroll Lock";

    /// <summary>The key that shows and focuses the Qound window.</summary>
    public string OpenQoundKey { get; init; } = "Ctrl+Alt+Q";

    // General

    /// <summary>Start Qound hidden in the tray when Windows starts.</summary>
    public bool StartWithWindows { get; init; } = true;

    /// <summary>Closing the window keeps Qound running in the tray.</summary>
    public bool CloseToTray { get; init; } = true;

    /// <summary>True once the first-close dialog has been shown, so it never shows again.</summary>
    public bool FirstCloseDialogShown { get; init; }

    /// <summary>Check GitHub Releases for updates once a day.</summary>
    public bool CheckForUpdates { get; init; } = true;

    // Devices: an empty id means the Windows default device.

    /// <summary>The Speaker device id. Empty means the Windows default playback device.</summary>
    public string SpeakerDeviceId { get; init; } = "";

    /// <summary>The Mic device id. Empty means the Windows default recording device.</summary>
    public string MicDeviceId { get; init; } = "";

    /// <summary>The Virtual Mic device id. Empty means CABLE Input when found.</summary>
    public string VirtualMicDeviceId { get; init; } = "";

    // Setup

    /// <summary>True once setup has been finished.</summary>
    public bool SetupCompleted { get; init; }

    /// <summary>The setup step the wizard was on when it was closed midway. 0 is the first step.</summary>
    public int SetupStep { get; init; }

    // Window

    /// <summary>The main window's size and position, remembered when it closes. Centred 1120 x 700 by default.</summary>
    public WindowBounds WindowBounds { get; init; } = new();

    /// <summary>
    /// Returns a copy that is safe to use: percents clamped to 0 to 100, the setup step not below 0, unknown choices set back to their default, missing text
    /// made empty, and the version set to <see cref="CurrentVersion"/>.
    /// </summary>
    public QoundSettings Normalize() => this with
    {
        Version = CurrentVersion,
        PersonalVolume = Percent(PersonalVolume),
        OthersVolume = Percent(OthersVolume),
        MicVoiceVolume = Percent(MicVoiceVolume),
        NoiseStrength = Percent(NoiseStrength),
        NoiseCancellation = Enum.IsDefined(NoiseCancellation) ? NoiseCancellation : NoiseCancellation.Standard,
        PlayingClipRule = Enum.IsDefined(PlayingClipRule) ? PlayingClipRule : PlayingClipRule.Restart,
        SetupStep = Math.Max(0, SetupStep),
        StopAllKey = StopAllKey ?? "",
        ToggleHotkeysKey = ToggleHotkeysKey ?? "",
        OpenQoundKey = OpenQoundKey ?? "",
        SpeakerDeviceId = SpeakerDeviceId ?? "",
        MicDeviceId = MicDeviceId ?? "",
        VirtualMicDeviceId = VirtualMicDeviceId ?? "",
        WindowBounds = (WindowBounds ?? new WindowBounds()).Normalize(),
    };

    private static int Percent(int value) => Math.Clamp(value, 0, 100);
}
