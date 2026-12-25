using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

namespace Qound.App.Shell;

/// <summary>
/// Ensures one Qound instance per Windows user session via a named <see cref="Mutex"/> and
/// <see cref="EventWaitHandle"/>. A second launch calls <c>AllowSetForegroundWindow</c>, signals the running copy to
/// show itself (even during full screen, Q27), and exits immediately.
/// </summary>
public sealed partial class SingleInstance : IDisposable
{
    private const uint AsfwAny = 0xFFFFFFFF;

    private readonly Mutex mutex;
    private readonly EventWaitHandle showEvent;
    private readonly CancellationTokenSource listenCts = new();
    private Thread? listenThread;
    private bool ownsMutex;
    private bool disposed;

    private SingleInstance(Mutex mutex, EventWaitHandle showEvent, bool ownsMutex)
    {
        this.mutex = mutex;
        this.showEvent = showEvent;
        this.ownsMutex = ownsMutex;
    }

    public bool IsPrimary => ownsMutex;

    public static SingleInstance Acquire()
    {
        var sidHash = CurrentUserSidHash();
        var mutex = new Mutex(initiallyOwned: false, $@"Local\Qound-{sidHash}");
        var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\Qound-Show-{sidHash}");

        bool acquired;
        try
        {
            acquired = mutex.WaitOne(0, false);
        }
        catch (AbandonedMutexException)
        {
            // Previous copy crashed; we now own the mutex cleanly.
            acquired = true;
        }

        return new SingleInstance(mutex, showEvent, acquired);
    }

    /// <summary>Signals the existing primary instance to show and focus its window.</summary>
    public void SignalExistingInstance()
    {
        AllowSetForegroundWindow(AsfwAny);
        showEvent.Set();
    }

    /// <summary>Starts listening for second-launch signals on a background thread.</summary>
    public void StartListening(Action onShowRequested)
    {
        if (!ownsMutex || listenThread is not null)
        {
            return;
        }

        listenThread = new Thread(() =>
        {
            var handles = new WaitHandle[] { showEvent, listenCts.Token.WaitHandle };
            while (!listenCts.IsCancellationRequested)
            {
                if (WaitHandle.WaitAny(handles) == 0)
                {
                    onShowRequested();
                }
            }
        })
        {
            Name = "Qound.SingleInstance",
            IsBackground = true,
        };
        listenThread.Start();
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        listenCts.Cancel();
        listenThread?.Join(TimeSpan.FromMilliseconds(500));
        listenCts.Dispose();
        showEvent.Dispose();
        if (ownsMutex)
        {
            try
            {
                mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Owned by another thread during shutdown; safe to dispose.
            }

            ownsMutex = false;
        }

        mutex.Dispose();
    }

    private static string CurrentUserSidHash()
    {
        var sid = WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName;
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(sid));
        return Convert.ToHexString(hash)[..16];
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(uint dwProcessId);
}
