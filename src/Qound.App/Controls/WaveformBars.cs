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

    public static readonly DependencyProperty ActiveBrushProperty = DependencyProperty.Register(
        nameof(ActiveBrush), typeof(Brush), typeof(WaveformBars),
        new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        nameof(Progress), typeof(double), typeof(WaveformBars),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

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

    /// <summary>The bar colour behind the playhead while playing, for example <c>{StaticResource Brand.AmberOrange}</c>.</summary>
    public Brush ActiveBrush
    {
        get => (Brush)GetValue(ActiveBrushProperty);
        set => SetValue(ActiveBrushProperty, value);
    }

    /// <summary>Playback progress from 0 to 1. Bars up to this fraction fill with <see cref="ActiveBrush"/>.</summary>
    public double Progress
    {
        get => (double)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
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
        var progress = Math.Clamp(Progress, 0d, 1d);
        var peaks = Peaks;
        if (peaks is null || peaks.Count == 0)
        {
            var flat = new Pen(progress > 0d ? ActiveBrush : Brush, 1)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
            };
            flat.Freeze();
            context.DrawLine(flat, new Point(1, middle), new Point(width - 1, middle));
            return;
        }

        var step = width / peaks.Count;
        var thickness = Math.Clamp(step * 0.6, 1, 2.4);
        var idlePen = new Pen(Brush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        idlePen.Freeze();
        var activePen = progress > 0d
            ? new Pen(ActiveBrush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }
            : idlePen;
        if (!ReferenceEquals(activePen, idlePen))
        {
            activePen.Freeze();
        }

        var reach = Math.Max(0, middle - thickness / 2);
        for (var i = 0; i < peaks.Count; i++)
        {
            var x = step * (i + 0.5);
            var half = Math.Max(0.5, reach * peaks[i] / 255d);
            var barFraction = (i + 0.5) / peaks.Count;
            var pen = progress > 0d && barFraction <= progress ? activePen : idlePen;
            context.DrawLine(pen, new Point(x, middle - half), new Point(x, middle + half));
        }
    }
}
