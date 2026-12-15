using System.Windows;
using System.Windows.Media;

namespace Qound.App.Controls;

/// <summary>
/// The tile waveform: one rounded bar per peak (48 from the probe), centred and scaled to the control's height. An empty
/// waveform (not probed yet) draws a thin flat line.
/// </summary>
public sealed class WaveformBars : FrameworkElement
{
    public static readonly DependencyProperty PeaksProperty = DependencyProperty.Register(
        nameof(Peaks), typeof(IReadOnlyList<byte>), typeof(WaveformBars),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(
        nameof(Brush), typeof(Brush), typeof(WaveformBars),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Peak values 0 to 255.</summary>
    public IReadOnlyList<byte>? Peaks
    {
        get => (IReadOnlyList<byte>?)GetValue(PeaksProperty);
        set => SetValue(PeaksProperty, value);
    }

    /// <summary>The bar colour, for example <c>{StaticResource Waveform.Idle}</c>.</summary>
    public Brush Brush
    {
        get => (Brush)GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    protected override void OnRender(DrawingContext context)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var middle = height / 2;
        var peaks = Peaks;
        if (peaks is null || peaks.Count == 0)
        {
            var flat = new Pen(Brush, 1) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            flat.Freeze();
            context.DrawLine(flat, new Point(1, middle), new Point(width - 1, middle));
            return;
        }

        var step = width / peaks.Count;
        var thickness = Math.Clamp(step * 0.6, 1, 2.4);
        var pen = new Pen(Brush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        var reach = Math.Max(0, middle - thickness / 2);
        for (var i = 0; i < peaks.Count; i++)
        {
            var x = step * (i + 0.5);
            var half = Math.Max(0.5, reach * peaks[i] / 255d);
            context.DrawLine(pen, new Point(x, middle - half), new Point(x, middle + half));
        }
    }
}
