using System.Windows;
using System.Windows.Controls;

namespace Qound.App.Controls;

/// <summary>
/// A uniform grid of clip tiles: as many columns as fit with tiles at least <see cref="MinItemWidth"/> wide and
/// <see cref="Gap"/> between them (4 at the default window width). Columns are added and removed as the width changes.
/// </summary>
public sealed class TileGrid : Panel
{
    public static readonly DependencyProperty MinItemWidthProperty = DependencyProperty.Register(
        nameof(MinItemWidth), typeof(double), typeof(TileGrid),
        new FrameworkPropertyMetadata(200d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
        nameof(Gap), typeof(double), typeof(TileGrid),
        new FrameworkPropertyMetadata(10d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double MinItemWidth
    {
        get => (double)GetValue(MinItemWidthProperty);
        set => SetValue(MinItemWidthProperty, value);
    }

    public double Gap
    {
        get => (double)GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    /// <summary>How many columns fit in <paramref name="width"/>: at least one.</summary>
    public static int ColumnsFor(double width, double minItemWidth, double gap) =>
        double.IsInfinity(width) ? 4 : Math.Max(1, (int)((width + gap) / (minItemWidth + gap)));

    protected override Size MeasureOverride(Size available)
    {
        var columns = ColumnsFor(available.Width, MinItemWidth, Gap);
        var itemWidth = ItemWidth(available.Width, columns);
        var rowHeight = 0d;
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(itemWidth, double.PositiveInfinity));
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
        }

        var rows = (InternalChildren.Count + columns - 1) / columns;
        var width = double.IsInfinity(available.Width) ? columns * itemWidth + (columns - 1) * Gap : available.Width;
        return new Size(width, rows == 0 ? 0 : rows * rowHeight + (rows - 1) * Gap);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var columns = ColumnsFor(final.Width, MinItemWidth, Gap);
        var itemWidth = ItemWidth(final.Width, columns);
        var rowHeight = 0d;
        foreach (UIElement child in InternalChildren)
        {
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
        }

        for (var i = 0; i < InternalChildren.Count; i++)
        {
            var column = i % columns;
            var row = i / columns;
            InternalChildren[i].Arrange(new Rect(
                column * (itemWidth + Gap), row * (rowHeight + Gap), itemWidth, rowHeight));
        }

        return final;
    }

    private double ItemWidth(double width, int columns) =>
        double.IsInfinity(width) ? MinItemWidth : Math.Max(0, (width - (columns - 1) * Gap) / columns);
}
