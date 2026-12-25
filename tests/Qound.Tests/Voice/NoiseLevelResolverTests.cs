using Qound.Core.Settings;
using Qound.Core.Voice;

namespace Qound.Tests.Voice;

public sealed class NoiseLevelResolverTests
{
    [Fact]
    public void Standard_down_uses_high_quality_with_exact_Q29_message()
    {
        var r = NoiseLevelResolver.Resolve(NoiseCancellation.Standard, standardAvailable: false, highQualityAvailable: true);

        Assert.Equal(NoiseCancellation.HighQuality, r.EffectiveLevel);
        Assert.Equal("Standard is down, changed to High quality.", r.Message);
        Assert.Equal([NoiseCancellation.Standard], r.UnavailableLevels);
    }

    [Fact]
    public void High_quality_down_uses_standard_with_exact_Q29_message()
    {
        var r = NoiseLevelResolver.Resolve(NoiseCancellation.HighQuality, standardAvailable: true, highQualityAvailable: false);

        Assert.Equal(NoiseCancellation.Standard, r.EffectiveLevel);
        Assert.Equal("High quality is down, changed to Standard.", r.Message);
        Assert.Equal([NoiseCancellation.HighQuality], r.UnavailableLevels);
    }

    [Fact]
    public void Both_down_use_nc_off_with_exact_message()
    {
        var std = NoiseLevelResolver.Resolve(NoiseCancellation.Standard, standardAvailable: false, highQualityAvailable: false);
        Assert.Equal(NoiseCancellation.Off, std.EffectiveLevel);
        Assert.Equal("Standard is down, changed to NC Off.", std.Message);
        Assert.Contains(NoiseCancellation.Standard, std.UnavailableLevels);
        Assert.Contains(NoiseCancellation.HighQuality, std.UnavailableLevels);

        var hq = NoiseLevelResolver.Resolve(NoiseCancellation.HighQuality, standardAvailable: false, highQualityAvailable: false);
        Assert.Equal(NoiseCancellation.Off, hq.EffectiveLevel);
        Assert.Equal("High quality is down, changed to NC Off.", hq.Message);
    }

    [Fact]
    public void Available_level_and_off_return_no_message()
    {
        var std = NoiseLevelResolver.Resolve(NoiseCancellation.Standard, standardAvailable: true, highQualityAvailable: false);
        Assert.Equal(NoiseCancellation.Standard, std.EffectiveLevel);
        Assert.Null(std.Message);

        var off = NoiseLevelResolver.Resolve(NoiseCancellation.Off, standardAvailable: false, highQualityAvailable: false);
        Assert.Equal(NoiseCancellation.Off, off.EffectiveLevel);
        Assert.Null(off.Message);
    }

    [Fact]
    public void Missing_native_dll_reports_missing_without_throwing()
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), "qound-native-missing-" + Guid.NewGuid().ToString("N"));
        var result = NativeLibraryLoader.TryLoad(emptyDir, RnnoiseSuppressor.DllName);

        Assert.Equal(NativeLoadStatus.Missing, result.Status);
        Assert.Equal(IntPtr.Zero, result.Handle);
    }
}
