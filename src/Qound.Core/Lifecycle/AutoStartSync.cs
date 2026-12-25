namespace Qound.Core.Lifecycle;

/// <summary>Manages Qound's Start with Windows entry (HKCU\...\Run on Windows, no admin required).</summary>
public interface IAutoStart
{
    bool IsEnabled { get; }

    string? RegisteredCommand { get; }

    void Enable(string command);

    void Disable();
}

/// <summary>Keeps the OS Start with Windows entry in sync with <c>QoundSettings.StartWithWindows</c>.</summary>
public sealed class AutoStartSync(IAutoStart autoStart)
{
    public static string FormatCommand(string exePath) => $"\"{exePath}\" {StartupArgs.BackgroundFlag}";

    public void Apply(bool startWithWindows, string exePath)
    {
        if (!startWithWindows)
        {
            if (autoStart.IsEnabled)
            {
                autoStart.Disable();
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(exePath))
        {
            return;
        }

        var desired = FormatCommand(exePath);
        if (!autoStart.IsEnabled || !string.Equals(autoStart.RegisteredCommand, desired, StringComparison.OrdinalIgnoreCase))
        {
            autoStart.Enable(desired);
        }
    }
}
