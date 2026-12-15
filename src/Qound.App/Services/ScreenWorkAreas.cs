using System.Runtime.InteropServices;
using System.Windows;
using Qound.Core.Presentation;

namespace Qound.App.Services;

/// <summary>The work area (screen minus taskbar) of every connected screen, in WPF units, main screen first.</summary>
internal static class ScreenWorkAreas
{
    private const uint MonitorInfoPrimary = 1;

    private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr hdc, IntPtr rect, IntPtr data);

    /// <summary>
    /// Reads the screens from Windows. Qound is system-DPI aware (WPF's default), so Windows reports every screen in
    /// system-DPI pixels, and dividing by the system scale gives the same units as Window.Left and Top.
    /// </summary>
    public static IReadOnlyList<ScreenRect> Get()
    {
        var primary = new List<ScreenRect>();
        var others = new List<ScreenRect>();
        try
        {
            var scale = GetDpiForSystem() / 96.0;
            if (scale <= 0)
            {
                scale = 1;
            }

            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) =>
            {
                var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
                if (GetMonitorInfo(monitor, ref info))
                {
                    var work = info.Work;
                    var area = new ScreenRect(work.Left / scale, work.Top / scale, (work.Right - work.Left) / scale, (work.Bottom - work.Top) / scale);
                    ((info.Flags & MonitorInfoPrimary) != 0 ? primary : others).Add(area);
                }

                return true;
            }, IntPtr.Zero);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // Fall back to the main screen below.
        }

        var all = primary.Concat(others).ToList();
        if (all.Count == 0)
        {
            var main = SystemParameters.WorkArea;
            all.Add(new ScreenRect(main.Left, main.Top, main.Width, main.Height));
        }

        return all;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }
}
