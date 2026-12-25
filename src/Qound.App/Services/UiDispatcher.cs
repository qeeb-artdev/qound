using System.Windows.Threading;

namespace Qound.App.Services;

/// <summary>Runs work on the UI thread. Core raises events on timer and audio threads; view models go through this.</summary>
public sealed class UiDispatcher(Dispatcher dispatcher)
{
    /// <summary>Creates a ~30 Hz playback ticker running on this UI dispatcher.</summary>
    public PlaybackTicker CreateTicker(Action onTick) => new(dispatcher, onTick);

    /// <summary>Runs <paramref name="action"/> now when already on the UI thread, otherwise queues it there.</summary>
    public void Post(Action action)
    {
        if (dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.BeginInvoke(action);
        }
    }
}
