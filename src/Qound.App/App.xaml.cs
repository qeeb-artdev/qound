using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using Qound.App.Shell;
using Qound.Core.Lifecycle;

namespace Qound.App;

/// <summary>Starts Qound: enforces single instance, sets the default font, logs unexpected errors and hands over to <see cref="AppHost"/>.</summary>
public partial class App : Application
{
    private SingleInstance? singleInstance;
    private AppHost? host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        singleInstance = SingleInstance.Acquire();
        if (!singleInstance.IsPrimary)
        {
            singleInstance.SignalExistingInstance();
            singleInstance.Dispose();
            singleInstance = null;
            Shutdown();
            return;
        }

        UsePlusJakartaSansEverywhere();

        host = new AppHost();
        SessionEnding += (_, _) => host?.Quit();
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            host.Log.Error("Unexpected error.", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
            host.Log.Error("Unexpected error in a background task.", args.Exception);

        host.Start(StartupArgs.Parse(e.Args));
        singleInstance.StartListening(() => host.RequestShowFromUser());
    }

    protected override void OnExit(ExitEventArgs e)
    {
        host?.Dispose();
        singleInstance?.Dispose();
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
