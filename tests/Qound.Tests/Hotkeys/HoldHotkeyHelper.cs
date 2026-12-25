using System.Runtime.InteropServices;

namespace Qound.Tests.Hotkeys;

/// <summary>
/// Opt-in helper for hand-testing "taken by another app". Run with:
/// <c>$env:QOUND_HOTKEY_HOLD="1"; dotnet test --filter HoldHotkey</c>
/// Holds Ctrl+Alt+F9 for 60 seconds on Windows.
/// </summary>
public sealed class HotkeyHoldFactAttribute : FactAttribute
{
    public const string Variable = "QOUND_HOTKEY_HOLD";

    public HotkeyHoldFactAttribute()
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable(Variable) != "1")
        {
            Skip = $"Holds Ctrl+Alt+F9 for 60 s for hand tests. Set {Variable}=1 on Windows to run it.";
        }
    }
}

public sealed class HoldHotkeyHelper
{
    private const int HotkeyId = 0x514F;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModNoRepeat = 0x4000;
    private const uint VkF9 = 0x78;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(nint hWnd, int id);

    [HotkeyHoldFact]
    public void Hold_ctrl_alt_f9_for_60_seconds()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        Assert.True(
            RegisterHotKey(nint.Zero, HotkeyId, ModControl | ModAlt | ModNoRepeat, VkF9),
            $"Could not register Ctrl+Alt+F9 (Win32 error {Marshal.GetLastWin32Error()}).");
        try
        {
            Thread.Sleep(TimeSpan.FromSeconds(60));
        }
        finally
        {
            UnregisterHotKey(nint.Zero, HotkeyId);
        }
    }
}
