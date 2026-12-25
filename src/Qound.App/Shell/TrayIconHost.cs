using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CommunityToolkit.Mvvm.Input;
using H.NotifyIcon;
using Qound.Core.Lifecycle;
using Qound.Core.Settings;
using DrawingIcon = System.Drawing.Icon;

namespace Qound.App.Shell;

/// <summary>
/// Hosts the system tray icon via <see cref="TaskbarIcon"/> (H.NotifyIcon.Wpf). Left-click opens Qound; right-click
/// shows the 5-item frame 19 WPF menu styled with Qound's dark tokens. Never shows tray balloons or notifications
/// (CLAUDE rule 5).
/// </summary>
public sealed class TrayIconHost : IDisposable
{
    private readonly Action onOpen;
    private readonly Action onStopAll;
    private readonly Action onToggleHotkeys;
    private readonly Action<NoiseCancellation> onSelectNoise;
    private readonly Action onQuit;
    private readonly byte[] normalIconBytes;
    private readonly byte[] dimmedIconBytes;
    private readonly TaskbarIcon taskbarIcon;
    private bool? currentDimmed;
    private bool disposed;

    public TrayIconHost(
        Action onOpen,
        Action onStopAll,
        Action onToggleHotkeys,
        Action<NoiseCancellation> onSelectNoise,
        Action onQuit)
    {
        this.onOpen = onOpen;
        this.onStopAll = onStopAll;
        this.onToggleHotkeys = onToggleHotkeys;
        this.onSelectNoise = onSelectNoise;
        this.onQuit = onQuit;

        normalIconBytes = LoadIconBytes("Assets/Icons/Qound-tray.ico");
        dimmedIconBytes = LoadIconBytes("Assets/Icons/Qound-tray-dimmed.ico");

        taskbarIcon = new TaskbarIcon
        {
            Icon = CreateIcon(normalIconBytes),
            ToolTipText = TrayMenuModel.NormalTooltip,
            LeftClickCommand = new RelayCommand(onOpen),
            NoLeftClickDelay = true,
            MenuActivation = H.NotifyIcon.Core.PopupActivationMode.RightClick,
        };
        currentDimmed = false;
        taskbarIcon.ForceCreate();
    }

    /// <summary>Updates the tray icon (normal vs dimmed), tooltip, and 5-item WPF ContextMenu on the UI thread.</summary>
    public void Update(TrayMenuModel model)
    {
        if (disposed)
        {
            return;
        }

        // H.NotifyIcon disposes the previous Icon when Icon changes, so create a fresh instance only when state flips.
        if (currentDimmed != model.UseDimmedIcon)
        {
            currentDimmed = model.UseDimmedIcon;
            taskbarIcon.Icon = CreateIcon(model.UseDimmedIcon ? dimmedIconBytes : normalIconBytes);
        }

        taskbarIcon.ToolTipText = model.Tooltip;
        taskbarIcon.ContextMenu = BuildMenu(model);
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        taskbarIcon.Dispose();
    }

    private ContextMenu BuildMenu(TrayMenuModel model)
    {
        var menu = new ContextMenu
        {
            Style = (Style)Application.Current.FindResource("ContextMenu.Qound"),
        };
        var itemStyle = (Style)Application.Current.FindResource("MenuItem.Qound");
        var separatorStyle = (Style)Application.Current.FindResource("Separator.Qound");

        foreach (var item in model.Items)
        {
            if (item.Kind == TrayItemKind.Quit)
            {
                menu.Items.Add(new Separator { Style = separatorStyle });
            }

            var menuItem = new MenuItem
            {
                Style = itemStyle,
                Header = item.Label,
            };

            switch (item.Kind)
            {
                case TrayItemKind.OpenQound:
                    menuItem.Click += (_, _) => onOpen();
                    break;
                case TrayItemKind.StopAllSounds:
                    menuItem.Click += (_, _) => onStopAll();
                    break;
                case TrayItemKind.ToggleHotkeys:
                    menuItem.Click += (_, _) => onToggleHotkeys();
                    break;
                case TrayItemKind.NoiseCancellation when item.SubItems is not null:
                    foreach (var option in item.SubItems)
                    {
                        var sub = new MenuItem
                        {
                            Style = itemStyle,
                            Header = option.Label,
                            IsEnabled = option.IsEnabled,
                        };
                        if (option.IsSelected)
                        {
                            sub.Icon = new Controls.Icon
                            {
                                Data = (Geometry)Application.Current.FindResource("Icon.Check"),
                                Width = 13,
                                Height = 13,
                                Foreground = (System.Windows.Media.Brush)Application.Current.FindResource("Brand.AmberOrange"),
                            };
                        }

                        var level = option.Level;
                        sub.Click += (_, _) => onSelectNoise(level);
                        menuItem.Items.Add(sub);
                    }

                    break;
                case TrayItemKind.Quit:
                    menuItem.Click += (_, _) => onQuit();
                    break;
            }

            menu.Items.Add(menuItem);
        }

        return menu;
    }

    private static byte[] LoadIconBytes(string relativePath)
    {
        var info = Application.GetResourceStream(new Uri($"pack://application:,,,/{relativePath}"));
        if (info is null)
        {
            throw new InvalidOperationException($"Missing tray icon resource '{relativePath}'.");
        }

        using var stream = info.Stream;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static DrawingIcon CreateIcon(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes, writable: false);
        return new DrawingIcon(ms);
    }
}
