using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace Qound.App;

/// <summary>Starts Qound: sets the default font, logs unexpected errors and hands over to <see cref="AppHost"/>.</summary>
public partial class App : Application
{
    private AppHost? host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        UsePlusJakartaSansEverywhere();

        host = new AppHost();
        SessionEnding += (_, _) => host?.Quit();
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            host.Log.Error("Unexpected error.", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
            host.Log.Error("Unexpected error in a background task.", args.Exception);

        host.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        host?.Dispose();
        base.OnExit(e);
    }

    /// <summary>Makes Plus Jakarta Sans, from the embedded font files, the default for every window and popup.</summary>
    private static void UsePlusJakartaSansEverywhere()
    {
        var font = new FontFamily(new Uri("pack://application:,,,/"), "./Assets/Fonts/#Plus Jakarta Sans");
        var metadata = () => new FrameworkPropertyMetadata(font, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure);
        TextElement.FontFamilyProperty.OverrideMetadata(typeof(Window), metadata());
        TextElement.FontFamilyProperty.OverrideMetadata(typeof(ContextMenu), metadata());
        TextElement.FontFamilyProperty.OverrideMetadata(typeof(ToolTip), metadata());
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Logged, then Qound closes as before. The "closed unexpectedly" message at the next start comes with step 4.
        host?.Log.Error("Unexpected error.", e.Exception);
    }
}
