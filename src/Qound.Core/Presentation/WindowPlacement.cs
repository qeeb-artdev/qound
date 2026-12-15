using Qound.Core.Settings;

namespace Qound.Core.Presentation;

/// <summary>A rectangle in WPF units, such as a screen's work area (the screen without the taskbar).</summary>
public readonly record struct ScreenRect(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;

    public double Bottom => Top + Height;

    /// <summary>The overlap with another rectangle, or an empty one when they don't touch.</summary>
    public ScreenRect Intersect(ScreenRect other)
    {
        var left = Math.Max(Left, other.Left);
        var top = Math.Max(Top, other.Top);
        var right = Math.Min(Right, other.Right);
        var bottom = Math.Min(Bottom, other.Bottom);
        return right > left && bottom > top ? new ScreenRect(left, top, right - left, bottom - top) : default;
    }

    public double Area => Width * Height;
}

/// <summary>Puts a remembered window back where the user can reach it.</summary>
public static class WindowPlacement
{
    /// <summary>How much of the window's top edge must be on a screen for the saved position to be kept.</summary>
    public const double MinVisibleWidth = 100;

    /// <inheritdoc cref="MinVisibleWidth"/>
    public const double MinVisibleHeight = 30;

    /// <summary>
    /// Returns bounds that are visible on one of <paramref name="workAreas"/> (the first is the main screen). A saved
    /// position is kept when at least 100 x 30 of the window's top edge is on a screen, so it can still be dragged.
    /// Otherwise, for example after a monitor was unplugged, the window moves to the screen holding most of it (or the
    /// main screen), shrinks to fit if needed, and is centred there. A window with no saved position is centred on
    /// the main screen.
    /// </summary>
    public static WindowBounds Fit(WindowBounds bounds, IReadOnlyList<ScreenRect> workAreas)
    {
        bounds = bounds.Normalize();
        if (workAreas.Count == 0)
        {
            return bounds;
        }

        if (bounds is { Left: { } left, Top: { } top })
        {
            var topEdge = new ScreenRect(left, top, bounds.Width, MinVisibleHeight);
            if (workAreas.Any(area => topEdge.Intersect(area) is { Width: >= MinVisibleWidth, Height: >= MinVisibleHeight }))
            {
                return bounds;
            }

            var window = new ScreenRect(left, top, bounds.Width, bounds.Height);
            var best = workAreas.MaxBy(area => window.Intersect(area).Area);
            return CentreOn(window.Intersect(best).Area > 0 ? best : workAreas[0], bounds);
        }

        return CentreOn(workAreas[0], bounds);
    }

    private static WindowBounds CentreOn(ScreenRect area, WindowBounds bounds)
    {
        var width = Math.Min(bounds.Width, area.Width);
        var height = Math.Min(bounds.Height, area.Height);
        return bounds with
        {
            Width = width,
            Height = height,
            Left = area.Left + ((area.Width - width) / 2),
            Top = area.Top + ((area.Height - height) / 2),
        };
    }
}
