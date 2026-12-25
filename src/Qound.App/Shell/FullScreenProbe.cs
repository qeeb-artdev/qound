using System.Runtime.InteropServices;
using Qound.Core.Lifecycle;

namespace Qound.App.Shell;

/// <summary>Queries <c>SHQueryUserNotificationState</c> so background events never draw over full-screen games (CLAUDE rule 5).</summary>
public sealed partial class FullScreenProbe : IFullScreenProbe
{
    private const int QunsBusy = 2;
    private const int QunsRunningD3dFullScreen = 3;
    private const int QunsPresentationMode = 4;

    public bool IsSomethingFullScreen()
    {
        if (SHQueryUserNotificationState(out var state) != 0)
        {
            return false;
        }

        return state is QunsBusy or QunsRunningD3dFullScreen or QunsPresentationMode;
    }

    [LibraryImport("shell32.dll")]
    private static partial int SHQueryUserNotificationState(out int pquns);
}
