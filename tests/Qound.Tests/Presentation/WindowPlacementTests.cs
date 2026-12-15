using Qound.Core.Presentation;
using Qound.Core.Settings;

namespace Qound.Tests.Presentation;

public sealed class WindowPlacementTests
{
    private static readonly ScreenRect Main = new(0, 0, 1920, 1040);
    private static readonly ScreenRect Right = new(1920, 0, 1920, 1040);
    private static readonly ScreenRect Left = new(-1920, 0, 1920, 1040);

    private static WindowBounds At(double left, double top, double width = 1120, double height = 700) =>
        new() { Left = left, Top = top, Width = width, Height = height };

    [Fact]
    public void A_position_on_a_connected_screen_is_kept()
    {
        var saved = At(2100, 120) with { Maximized = true };

        Assert.Equal(saved, WindowPlacement.Fit(saved, [Main, Right]));
    }

    [Fact]
    public void A_screen_left_of_the_main_one_is_fine()
    {
        var saved = At(-1500, 50);

        Assert.Equal(saved, WindowPlacement.Fit(saved, [Main, Left]));
    }

    [Fact]
    public void Window_on_an_unplugged_monitor_moves_to_the_main_screen_centred()
    {
        var fitted = WindowPlacement.Fit(At(2100, 120) with { Maximized = true }, [Main]);

        Assert.Equal(At(400, 170) with { Maximized = true }, fitted);
    }

    [Fact]
    public void Window_with_too_little_top_edge_showing_is_moved_back()
    {
        // Only 40 px of the title area is left on the main screen.
        var fitted = WindowPlacement.Fit(At(1880, 100), [Main]);

        Assert.Equal(At(400, 170), fitted);
    }

    [Fact]
    public void Window_whose_top_edge_is_above_every_screen_is_moved_back()
    {
        var fitted = WindowPlacement.Fit(At(100, -500), [Main]);

        Assert.Equal(At(400, 170), fitted);
    }

    [Fact]
    public void Window_moves_to_the_screen_that_holds_most_of_it()
    {
        // Top edge above the right screen, most of the window on it.
        var fitted = WindowPlacement.Fit(At(2200, -40), [Main, Right]);

        Assert.Equal(At(1920 + 400, 170), fitted);
    }

    [Fact]
    public void Window_bigger_than_the_screen_left_is_shrunk_to_fit()
    {
        ScreenRect laptop = new(0, 0, 1280, 680);

        var fitted = WindowPlacement.Fit(At(2000, 0, 1600, 1000), [laptop]);

        Assert.Equal(At(0, 0, 1280, 680), fitted);
    }

    [Fact]
    public void No_saved_position_is_centred_on_the_main_screen()
    {
        var fitted = WindowPlacement.Fit(new WindowBounds(), [Right, Main]);

        Assert.Equal(At(1920 + 400, 170), fitted);
    }

    [Fact]
    public void With_no_screens_reported_the_bounds_stay()
    {
        var saved = At(5000, 5000);

        Assert.Equal(saved, WindowPlacement.Fit(saved, []));
    }
}
