using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;

namespace Qound.App.Library;

/// <summary>The Library page. Handles file/folder drops, tile reorder drag-and-drop, and inline rename focus.</summary>
public partial class LibraryView : UserControl
{
    private const string TileDragFormat = "Qound.ClipTile";

    private Point? dragStart;
    private ClipTileViewModel? dragSource;

    public LibraryView() => InitializeComponent();

    /// <summary>Files and folders only: anything else (browser images, links, text) gets no drop cursor.</summary>
    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(TileDragFormat))
        {
            e.Effects = DataContext is LibraryViewModel vm && vm.CanReorder
                ? DragDropEffects.Move
                : DragDropEffects.None;
            return;
        }

        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(TileDragFormat))
        {
            if (DataContext is LibraryViewModel vm)
            {
                vm.ClearDropTargets();
            }

            return;
        }

        e.Handled = true;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0
            && DataContext is LibraryViewModel viewModel)
        {
            viewModel.Import(paths);
        }
    }

    private void OnTileMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ClipTileViewModel tile } && !tile.IsRenaming)
        {
            dragStart = e.GetPosition(null);
            dragSource = tile;
        }
    }

    private void OnTileMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || dragStart is not { } start || dragSource is not { } source)
        {
            dragStart = null;
            dragSource = null;
            return;
        }

        var current = e.GetPosition(null);
        if (Math.Abs(current.X - start.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(current.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        dragStart = null;
        dragSource = null;
        if (DataContext is LibraryViewModel vm && vm.CanReorder && sender is DependencyObject element)
        {
            DragDrop.DoDragDrop(element, new DataObject(TileDragFormat, source), DragDropEffects.Move);
            vm.ClearDropTargets();
        }
    }

    private void OnTileDragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(TileDragFormat))
        {
            return;
        }

        if (e.Data.GetData(TileDragFormat) is ClipTileViewModel source
            && sender is FrameworkElement { DataContext: ClipTileViewModel target }
            && DataContext is LibraryViewModel vm
            && vm.CanReorder
            && source.Id != target.Id)
        {
            e.Effects = DragDropEffects.Move;
            target.IsDropTarget = true;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void OnTileDragLeave(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(TileDragFormat)
            && sender is FrameworkElement { DataContext: ClipTileViewModel target })
        {
            target.IsDropTarget = false;
        }
    }

    private void OnTileDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(TileDragFormat))
        {
            return;
        }

        e.Handled = true;
        if (e.Data.GetData(TileDragFormat) is ClipTileViewModel source
            && sender is FrameworkElement { DataContext: ClipTileViewModel target }
            && DataContext is LibraryViewModel vm)
        {
            target.IsDropTarget = false;
            vm.MoveTile(source, target);
        }
    }

    private void OnRenameBoxVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true && sender is TextBox box)
        {
            Dispatcher.BeginInvoke(() =>
            {
                box.Focus();
                box.SelectAll();
            });
        }
    }

    private void OnRenameBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox { DataContext: ClipTileViewModel tile } || DataContext is not LibraryViewModel vm)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            vm.CommitRename(tile);
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            vm.CancelRename(tile);
        }
    }

    private void OnRenameBoxLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox { DataContext: ClipTileViewModel tile } && DataContext is LibraryViewModel vm)
        {
            vm.CommitRename(tile);
        }
    }

    private void OnTileVolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TileFromMenuElement(sender) is { } tile && DataContext is LibraryViewModel vm)
        {
            vm.PreviewVolume(tile);
        }
    }

    private void OnTileVolumeDragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (TileFromMenuElement(sender) is { } tile && DataContext is LibraryViewModel vm)
        {
            vm.CommitVolume(tile);
        }
    }

    private void OnTileVolumeLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (TileFromMenuElement(sender) is { } tile && DataContext is LibraryViewModel vm)
        {
            vm.CommitVolume(tile);
        }
    }

    private void OnTileContextMenuClosed(object sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu { PlacementTarget: FrameworkElement { DataContext: ClipTileViewModel tile } }
            && DataContext is LibraryViewModel vm)
        {
            vm.CommitVolume(tile);
        }
    }

    private static ClipTileViewModel? TileFromMenuElement(object sender) =>
        sender is FrameworkElement { Tag: ClipTileViewModel tile } ? tile : null;
}

/// <summary>Collapsed for null or empty text, visible otherwise.</summary>
public sealed class NullToCollapsedConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is null || value is string { Length: 0 } ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Visible for false, collapsed for true.</summary>
public sealed class FalseToVisibleConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
