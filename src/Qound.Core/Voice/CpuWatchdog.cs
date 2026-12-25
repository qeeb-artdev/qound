namespace Qound.Core.Voice;

/// <summary>
/// Pure CPU overload detector for High quality noise cancellation. Ignores the first 1 s warm-up after start, considers
/// a frame overloaded when processing exceeds 100% of frame duration (10 ms) or capture backlog exceeds 2 frames, and
/// triggers once after 2 continuous seconds of overload. Short spikes reset the overload timer.
/// </summary>
public sealed class CpuWatchdog
{
    public static readonly TimeSpan WarmupDuration = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan OverloadThreshold = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan FrameBudget = TimeSpan.FromMilliseconds(10);
    public const int MaxBacklogFrames = 2;

    private readonly TimeProvider time;
    private DateTimeOffset startedAt;
    private DateTimeOffset? overloadSince;
    private bool triggered;

    public CpuWatchdog(TimeProvider time)
    {
        this.time = time;
        startedAt = time.GetUtcNow();
    }

    public bool HasTriggered => triggered;

    public void Reset()
    {
        startedAt = time.GetUtcNow();
        overloadSince = null;
        triggered = false;
    }

    /// <summary>
    /// Feeds one processed frame's timing and waiting backlog. Returns true ONCE on the exact transition where
    /// continuous overload reaches <see cref="OverloadThreshold"/>.
    /// </summary>
    public bool RecordFrame(TimeSpan processingDuration, int backlogFrames)
    {
        if (triggered)
        {
            return false;
        }

        var now = time.GetUtcNow();
        if (now - startedAt < WarmupDuration)
        {
            overloadSince = null;
            return false;
        }

        var overloaded = processingDuration > FrameBudget || backlogFrames > MaxBacklogFrames;
        if (!overloaded)
        {
            overloadSince = null;
            return false;
        }

        overloadSince ??= now;
        if (now - overloadSince.Value >= OverloadThreshold)
        {
            triggered = true;
            return true;
        }

        return false;
    }
}
