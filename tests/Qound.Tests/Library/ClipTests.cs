using Qound.Core.Library;

namespace Qound.Tests.Library;

public sealed class ClipTests
{
    private static Clip WithPeaks(params byte[] peaks) => new()
    {
        Id = new Guid("6a1f8c2e-0b7d-4c55-9e3a-2f4d8b6c1a90"),
        Name = "Airhorn",
        FileName = "Airhorn.mp3",
        Waveform = Waveform.From(peaks),
    };

    [Fact]
    public void Clips_with_the_same_waveform_values_in_different_arrays_are_equal()
    {
        var a = WithPeaks(1, 2, 3);
        var b = WithPeaks(1, 2, 3);

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Clips_with_different_waveform_values_are_not_equal()
    {
        Assert.NotEqual(WithPeaks(1, 2, 3), WithPeaks(1, 2, 4));
        Assert.NotEqual(WithPeaks(1, 2, 3), WithPeaks(1, 2));
    }

    [Fact]
    public void Waveform_keeps_its_own_copy_of_the_peaks()
    {
        var peaks = new byte[] { 9, 9 };
        var waveform = Waveform.From(peaks);

        peaks[0] = 0;

        Assert.Equal(new byte[] { 9, 9 }, waveform.Peaks.ToArray());
    }

    [Fact]
    public void Defaults_match_the_spec()
    {
        var clip = new Clip();

        Assert.Equal(100, clip.VolumePercent);
        Assert.Null(clip.Hotkey);
        Assert.Null(clip.Duration);
        Assert.True(clip.Waveform.IsEmpty);
        Assert.False(clip.IsMissing);
        Assert.False(clip.CannotPlay);
    }

    [Theory]
    [InlineData(600, false)]
    [InlineData(601, true)]
    public void Long_means_over_10_minutes(int seconds, bool isLong)
    {
        Assert.Equal(isLong, new Clip { Duration = TimeSpan.FromSeconds(seconds) }.IsLong);
    }

    [Fact]
    public void Unknown_duration_is_not_long()
    {
        Assert.False(new Clip().IsLong);
    }
}
