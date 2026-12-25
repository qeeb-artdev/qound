using Microsoft.Extensions.Time.Testing;
using Qound.Core.Voice;

namespace Qound.Tests.Voice;

public sealed class CpuWatchdogTests
{
    [Fact]
    public void Ignores_first_second_and_triggers_once_after_two_seconds_of_overload()
    {
        var time = new FakeTimeProvider();
        var watchdog = new CpuWatchdog(time);

        // First second (warm-up): heavy frames ignored
        for (var i = 0; i < 10; i++)
        {
            Assert.False(watchdog.RecordFrame(TimeSpan.FromMilliseconds(20), backlogFrames: 5));
            time.Advance(TimeSpan.FromMilliseconds(95));
        }

        // Advance past 1 s warm-up
        time.Advance(TimeSpan.FromMilliseconds(100));

        // 1.9 seconds of overload does not trigger
        Assert.False(watchdog.RecordFrame(TimeSpan.FromMilliseconds(12), backlogFrames: 0));
        time.Advance(TimeSpan.FromMilliseconds(1900));
        Assert.False(watchdog.RecordFrame(TimeSpan.FromMilliseconds(12), backlogFrames: 0));

        // 2.0 seconds triggers ONCE
        time.Advance(TimeSpan.FromMilliseconds(100));
        Assert.True(watchdog.RecordFrame(TimeSpan.FromMilliseconds(12), backlogFrames: 0));
        Assert.True(watchdog.HasTriggered);

        // Never triggers a second time
        time.Advance(TimeSpan.FromSeconds(5));
        Assert.False(watchdog.RecordFrame(TimeSpan.FromMilliseconds(25), backlogFrames: 5));
    }

    [Fact]
    public void Short_spikes_reset_the_overload_timer()
    {
        var time = new FakeTimeProvider();
        var watchdog = new CpuWatchdog(time);
        time.Advance(TimeSpan.FromSeconds(2));

        Assert.False(watchdog.RecordFrame(TimeSpan.FromMilliseconds(15), backlogFrames: 0));
        time.Advance(TimeSpan.FromMilliseconds(1500));
        // Healthy frame resets the timer
        Assert.False(watchdog.RecordFrame(TimeSpan.FromMilliseconds(3), backlogFrames: 0));
        time.Advance(TimeSpan.FromMilliseconds(1000));
        // Only 0 s of new overload -> does not trigger
        Assert.False(watchdog.RecordFrame(TimeSpan.FromMilliseconds(15), backlogFrames: 3));
        time.Advance(TimeSpan.FromMilliseconds(1500));
        Assert.False(watchdog.RecordFrame(TimeSpan.FromMilliseconds(15), backlogFrames: 3));
        time.Advance(TimeSpan.FromMilliseconds(500));
        Assert.True(watchdog.RecordFrame(TimeSpan.FromMilliseconds(15), backlogFrames: 3));
    }
}
