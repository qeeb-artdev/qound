using Microsoft.Win32;
using Qound.Core.Lifecycle;

namespace Qound.App.Shell;

/// <summary>Writes Qound's Start with Windows entry under <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c> (no admin).</summary>
public sealed class RegistryAutoStart : IAutoStart
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Qound";

    public bool IsEnabled => !string.IsNullOrWhiteSpace(RegisteredCommand);

    public string? RegisteredCommand
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return key?.GetValue(ValueName) as string;
        }
    }

    public void Enable(string command)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
        key.SetValue(ValueName, command, RegistryValueKind.String);
    }

    public void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
