using Qound.Core.Presentation;

namespace Qound.Tests.Presentation;

public sealed class TimeTextTests
{
    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(2.9, "0:02")]
    [InlineData(65, "1:05")]
    [InlineData(725, "12:05")]
    public void Short_clip_shows_minutes_and_seconds(double seconds, string expected) =>
        Assert.Equal(expected, TimeText.Clip(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Long_clip_shows_hours() =>
        Assert.Equal("1:02:03", TimeText.Clip(new TimeSpan(1, 2, 3)));

    [Fact]
    public void Progress_shows_both_times() =>
        Assert.Equal("0:01 / 0:02", TimeText.Progress(TimeSpan.FromSeconds(1.4), TimeSpan.FromSeconds(2)));

    [Fact]
    public void Negative_time_shows_zero() =>
        Assert.Equal("0:00", TimeText.Clip(TimeSpan.FromSeconds(-3)));
}
