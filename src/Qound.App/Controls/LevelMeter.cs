using System.Windows;
using System.Windows.Media;
using Qound.Core.Meters;

namespace Qound.App.Controls;

/// <summary>
/// Striped horizontal level meter (DESIGN "Level meter"): 24 stripes, 2 px gaps, 10 px high, green 0..65%, yellow
/// 65..85%, red 85..100%, with unlit Off colours and a single held peak stripe. Uses colour tokens only.
/// </summary>
public sealed class LevelMeter : FrameworkElement
{
    private const double Gap = 2d;

    public static readonly DependencyProperty ReadingProperty = DependencyProperty.Register(
        nameof(Reading), typeof(MeterReading), typeof(LevelMeter),
        new FrameworkPropertyMetadata(MeterReading.Silent, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GreenBrushProperty = DependencyProperty.Register(
        nameof(GreenBrush), typeof(Brush), typeof(LevelMeter),
        new FrameworkPropertyMetadata(Brushes.LimeGreen, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty YellowBrushProperty = DependencyProperty.Register(
        nameof(YellowBrush), typeof(Brush), typeof(LevelMeter),
        new FrameworkPropertyMetadata(Brushes.Gold, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RedBrushProperty = DependencyProperty.Register(
        nameof(RedBrush), typeof(Brush), typeof(LevelMeter),
        new FrameworkPropertyMetadata(Brushes.Red, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GreenOffBrushProperty = DependencyProperty.Register(
        nameof(GreenOffBrush), typeof(Brush), typeof(LevelMeter),
        new FrameworkPropertyMetadata(Brushes.DarkGreen, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty YellowOffBrushProperty = DependencyProperty.Register(
        nameof(YellowOffBrush), typeof(Brush), typeof(LevelMeter),
        new FrameworkPropertyMetadata(Brushes.Olive, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RedOffBrushProperty = DependencyProperty.Register(
        nameof(RedOffBrush), typeof(Brush), typeof(LevelMeter),
        new FrameworkPropertyMetadata(Brushes.DarkRed, FrameworkPropertyMetadataOptions.AffectsRender));

    public LevelMeter() => Height = 10;

    public MeterReading Reading
    {
        get => (MeterReading)GetValue(ReadingProperty);
        set => SetValue(ReadingProperty, value);
    }

    public Brush GreenBrush
    {
        get => (Brush)GetValue(GreenBrushProperty);
        set => SetValue(GreenBrushProperty, value);
    }

    public Brush YellowBrush
    {
        get => (Brush)GetValue(YellowBrushProperty);
        set => SetValue(YellowBrushProperty, value);
    }

    public Brush RedBrush
    {
        get => (Brush)GetValue(RedBrushProperty);
        set => SetValue(RedBrushProperty, value);
    }

    public Brush GreenOffBrush
    {
        get => (Brush)GetValue(GreenOffBrushProperty);
        set => SetValue(GreenOffBrushProperty, value);
    }

    public Brush YellowOffBrush
    {
        get => (Brush)GetValue(YellowOffBrushProperty);
        set => SetValue(YellowOffBrushProperty, value);
    }

    public Brush RedOffBrush
    {
        get => (Brush)GetValue(RedOffBrushProperty);
        set => SetValue(RedOffBrushProperty, value);
    }

    protected override void OnRender(DrawingContext context)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        const int count = MeterModel.StripeCount;
        var stripeWidth = Math.Max(1d, (width - (count - 1) * Gap) / count);
        var reading = Reading;

        for (var i = 0; i < count; i++)
        {
            var lit = i < reading.LitCount || i == reading.PeakIndex;
            var zone = MeterModel.ZoneForStripe(i);
            var brush = (zone, lit) switch
            {
                (MeterZone.Green, true) => GreenBrush,
                (MeterZone.Yellow, true) => YellowBrush,
                (MeterZone.Red, true) => RedBrush,
                (MeterZone.Green, false) => GreenOffBrush,
                (MeterZone.Yellow, false) => YellowOffBrush,
                _ => RedOffBrush,
            };

            var x = i * (stripeWidth + Gap);
            context.DrawRoundedRectangle(brush, null, new Rect(x, 0, stripeWidth, height), 2, 2);
        }
    }
}
