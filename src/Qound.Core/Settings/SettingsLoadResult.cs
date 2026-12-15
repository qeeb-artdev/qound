namespace Qound.Core.Settings;

/// <summary>The settings that were loaded, and a message to show if they had to be reset.</summary>
/// <param name="Settings">The loaded settings, or the defaults.</param>
/// <param name="Message">The exact message to show, or null when nothing went wrong.</param>
public sealed record SettingsLoadResult(QoundSettings Settings, string? Message)
{
    /// <summary>True when the file was damaged and the defaults were loaded instead.</summary>
    public bool WasReset => Message is not null;
}

/// <summary>Old and new settings, for the <see cref="SettingsStore.Changed"/> event.</summary>
public sealed class SettingsChangedEventArgs(QoundSettings oldSettings, QoundSettings newSettings) : EventArgs
{
    public QoundSettings OldSettings { get; } = oldSettings;

    public QoundSettings NewSettings { get; } = newSettings;
}

/// <summary>The exact wording from the behaviour spec.</summary>
public static class SettingsMessages
{
    public const string Reset = "Settings were reset because the file was damaged.";
}
