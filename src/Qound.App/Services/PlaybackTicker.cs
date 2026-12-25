using System.Windows.Threading;

namespace Qound.App.Services;

/// <summary>
/// A ~30 Hz UI timer that polls active clip progress and time while a clip plays. Stops when nothing is playing so
/// idle windows use zero timer ticks.
/// </summary>
public sealed class PlaybackTicker
{
    private readonly DispatcherTimer timer;
    private readonly Action onTick;

    public PlaybackTicker(Dispatcher dispatcher, Action onTick)
    {
        this.onTick = onTick;
        timer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Render, (_, _) => this.onTick(), dispatcher);
    }

    public void SetRunning(bool running)
    {
        if (running && !timer.IsEnabled)
        {
            timer.Start();
        }
        else if (!running && timer.IsEnabled)
        {
            timer.Stop();
        }
    }
}
