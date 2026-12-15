namespace Qound.Core.Settings;

/// <summary>
/// The main window's size and position, in WPF units. <see cref="Left"/> and <see cref="Top"/> are null until the
/// window has been placed once, which means "centred on the main screen".
/// </summary>
public sealed record WindowBounds
{
    public const double DefaultWidth = 1120;
    public const double DefaultHeight = 700;
    public const double MinWidth = 900;
    public const double MinHeight = 600;

    public double? Left { get; init; }

    public double? Top { get; init; }

    public double Width { get; init; } = DefaultWidth;

    public double Height { get; init; } = DefaultHeight;

    /// <summary>The window was maximized; <see cref="Width"/> and friends then hold its normal size.</summary>
    public bool Maximized { get; init; }

    /// <summary>
    /// Returns a copy that is safe to use: a broken position (not a number or infinite) becomes centred, a broken size
    /// becomes the default, and a size under the minimum is raised to it.
    /// </summary>
    public WindowBounds Normalize() => this with
    {
        Left = IsFinite(Left) ? Left : null,
        Top = IsFinite(Top) ? Top : null,
        Width = double.IsFinite(Width) ? Math.Max(Width, MinWidth) : DefaultWidth,
        Height = double.IsFinite(Height) ? Math.Max(Height, MinHeight) : DefaultHeight,
    };

    private static bool IsFinite(double? value) => value is { } v && double.IsFinite(v);
}
