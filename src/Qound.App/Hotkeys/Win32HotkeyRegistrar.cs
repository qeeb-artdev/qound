using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using Qound.Core.Hotkeys;

namespace Qound.App.Hotkeys;

/// <summary>
/// Registers global Windows hotkeys on a dedicated message-only window (HWND_MESSAGE), independent of MainWindow, so
/// hotkeys keep working when Qound is minimized or hidden in the tray.
/// </summary>
public sealed partial class Win32HotkeyRegistrar : IHotkeyRegistrar, IDisposable
{
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private const int ProbeId = 0x7FFF;
    private static readonly IntPtr HwndMessage = new(-3);

    private readonly Dispatcher dispatcher;
    private HwndSource? source;
    private bool disposed;

    public Win32HotkeyRegistrar(Dispatcher dispatcher)
    {
        this.dispatcher = dispatcher;
        RunOnUiThread(() =>
        {
            var parameters = new HwndSourceParameters("QoundHotkeySink")
            {
                ParentWindow = HwndMessage,
                WindowStyle = 0,
                Width = 0,
                Height = 0,
            };
            source = new HwndSource(parameters);
            source.AddHook(WndProc);
        });
    }

    public event EventHandler<int>? Pressed;

    public RegisterResult TryRegister(int id, KeyChord chord) => RunOnUiThread(() =>
    {
        if (disposed || source is null || source.Handle == IntPtr.Zero)
        {
            return RegisterResult.TakenByOtherApp;
        }

        var ok = RegisterHotKey(source.Handle, id, (uint)chord.Modifiers | ModNoRepeat, (uint)chord.Key);
        return ok ? RegisterResult.Ok : RegisterResult.TakenByOtherApp;
    });

    public void Unregister(int id) => RunOnUiThread(() =>
    {
        if (disposed || source is null || source.Handle == IntPtr.Zero)
        {
            return;
        }

        UnregisterHotKey(source.Handle, id);
    });

    public bool IsTakenByOtherApp(KeyChord chord) => RunOnUiThread(() =>
    {
        if (disposed || source is null || source.Handle == IntPtr.Zero)
        {
            return false;
        }

        if (RegisterHotKey(source.Handle, ProbeId, (uint)chord.Modifiers | ModNoRepeat, (uint)chord.Key))
        {
            UnregisterHotKey(source.Handle, ProbeId);
            return false;
        }

        return true;
    });

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        if (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
        {
            return;
        }

        RunOnUiThread(() =>
        {
            if (source is not null)
            {
                source.RemoveHook(WndProc);
                source.Dispose();
                source = null;
            }
        });
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey)
        {
            Pressed?.Invoke(this, wParam.ToInt32());
            handled = true;
        }

        return IntPtr.Zero;
    }

    private void RunOnUiThread(Action action)
    {
        if (dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.Invoke(action);
        }
    }

    private T RunOnUiThread<T>(Func<T> func) =>
        dispatcher.CheckAccess() ? func() : dispatcher.Invoke(func);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterHotKey(IntPtr hWnd, int id);
}
