namespace Qound.Core.Lifecycle;

/// <summary>Command-line startup flags. <c>--background</c> starts Qound hidden in the tray (used by Start with Windows).</summary>
public sealed record StartupArgs(bool StartHidden)
{
    public const string BackgroundFlag = "--background";

    public static StartupArgs Parse(IEnumerable<string>? args)
    {
        if (args is null)
        {
            return new StartupArgs(StartHidden: false);
        }

        var hidden = args.Any(a => string.Equals(a, BackgroundFlag, StringComparison.OrdinalIgnoreCase));
        return new StartupArgs(hidden);
    }
}
