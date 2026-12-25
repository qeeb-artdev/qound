using Microsoft.Extensions.Time.Testing;
using Qound.Core.Meters;

namespace Qound.Tests.Meters;

public sealed class MeterModelTests
{
    [Fact]
    public void Silence_lights_no_stripes_and_full_scale_lights_all_24()
    {
        var model = new MeterModel(new FakeTimeProvider());

        Assert.Equal(new MeterReading(0, -1), model.Update(0f));
        Assert.Equal(new MeterReading(24, 23), model.Update(1f));
        Assert.Equal(new MeterReading(24, 23), model.Update(1.5f));
    }

    [Fact]
    public void Colour_thresholds_at_65_and_85_percent()
    {
        Assert.Equal(MeterZone.Green, MeterModel.ZoneForStripe(0));
        Assert.Equal(MeterZone.Green, MeterModel.ZoneForStripe(14));  // 15/24 = 62.5%
        Assert.Equal(MeterZone.Yellow, MeterModel.ZoneForStripe(15)); // 16/24 = 66.7%
        Assert.Equal(MeterZone.Yellow, MeterModel.ZoneForStripe(19)); // 20/24 = 83.3%
        Assert.Equal(MeterZone.Red, MeterModel.ZoneForStripe(20));    // 21/24 = 87.5%
        Assert.Equal(MeterZone.Red, MeterModel.ZoneForStripe(23));    // 24/24 = 100%
    }

    [Fact]
    public void Peak_holds_for_one_and_a_half_seconds_then_falls()
    {
        var time = new FakeTimeProvider();
        var model = new MeterModel(time);

        var loud = model.Update(0.5f); // -6 dB -> ~22 stripes
        Assert.True(loud.LitCount >= 20);
        var heldIndex = loud.PeakIndex;

        time.Advance(TimeSpan.FromMilliseconds(1400));
        var stillHeld = model.Update(0f);
        Assert.Equal(0, stillHeld.LitCount);
        Assert.Equal(heldIndex, stillHeld.PeakIndex);

        time.Advance(TimeSpan.FromMilliseconds(150));
        var dropped = model.Update(0f);
        Assert.Equal(0, dropped.LitCount);
        Assert.Equal(-1, dropped.PeakIndex);
    }
}
