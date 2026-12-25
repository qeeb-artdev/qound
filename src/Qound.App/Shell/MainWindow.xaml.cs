using System.ComponentModel;
using System.Windows;
using Qound.Core.Settings;

namespace Qound.App.Shell;

/// <summary>
/// The main window. Uses the normal Windows title bar for now; the custom 40 px title bar comes in its own PR and goes
/// into <c>TitleBarHost</c> (row 0), with the brandmark and wordmark moving up from the sidebar.
/// </summary>
public partial class MainWindow : Window
{
    /// <param name="viewModel">The shell view model.</param>
    /// <param name="bounds">Where to open, already fitted to the screens connected now.</param>
    public MainWindow(ShellViewModel viewModel, WindowBounds bounds)
    {
        InitializeComponent();
        DataContext = viewModel;

        Width = bounds.Width;
        Height = bounds.Height;
        Left = bounds.Left ?? 0;
        Top = bounds.Top ?? 0;
        if (bounds.Maximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    /// <summary>Raised while the window closes or hides, with the size and position to remember.</summary>
    public event EventHandler<WindowBounds>? BoundsToSave;

    /// <summary>Optional handler invoked on user close; return true to intercept and keep the window running in tray.</summary>
    public Func<bool>? InterceptClose { get; set; }

    public void SaveCurrentBounds()
    {
        // When maximized or minimized, RestoreBounds holds the normal size and position.
        var normal = WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds;
        if (normal.IsEmpty)
        {
            return;
        }

        BoundsToSave?.Invoke(this, new WindowBounds
        {
            Left = normal.Left,
            Top = normal.Top,
            Width = normal.Width,
            Height = normal.Height,
            Maximized = WindowState == WindowState.Maximized,
        });
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel)
        {
            return;
        }

        SaveCurrentBounds();
        if (InterceptClose?.Invoke() == true)
        {
            e.Cancel = true;
        }
    }
}
