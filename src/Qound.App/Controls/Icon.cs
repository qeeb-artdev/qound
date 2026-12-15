using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qound.App.Controls;

/// <summary>
/// A Lucide line icon: the geometry is drawn on a 24 x 24 grid with a 2 px round stroke in <see cref="Control.Foreground"/>,
/// then scaled to the control's size, so the stroke scales with it. Size it with Width and Height (14 to 16 in the UI).
/// </summary>
public sealed class Icon : Control
{
    public static readonly DependencyProperty DataProperty =
        DependencyProperty.Register(nameof(Data), typeof(Geometry), typeof(Icon), new FrameworkPropertyMetadata(null));

    // Its look is the implicit Icon style in Themes/Controls.xaml.
    static Icon()
    {
        FocusableProperty.OverrideMetadata(typeof(Icon), new FrameworkPropertyMetadata(false));
        IsTabStopProperty.OverrideMetadata(typeof(Icon), new FrameworkPropertyMetadata(false));
    }

    /// <summary>The icon's geometry, for example <c>{StaticResource Icon.Library}</c>.</summary>
    public Geometry? Data
    {
        get => (Geometry?)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }
}
