using Microsoft.Extensions.Time.Testing;
using Qound.Core.Presentation;
using Qound.Core.Settings;
using Qound.Core.Voice;

namespace Qound.Tests.Voice;

public sealed class HighQualityFallbackTests : IDisposable
{
    private readonly string tempDir = Path.Combine(Path.GetTempPath(), "qound-hq-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider time = new();

    public void Dispose()
    {
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Fallback_switches_to_standard_saves_and_gives_exact_spec_message()
    {
        using var settings = new SettingsStore(tempDir, time);
        settings.Update(s => s with { NoiseCancellation = NoiseCancellation.HighQuality });
        using var messages = new MessageQueue(time);
        NoiseCancellation? applied = null;

        var fallback = new HighQualityFallback(settings, messages, () => true, l => applied = l);
        var result = fallback.Trigger();

        Assert.Equal(NoiseCancellation.Standard, result);
        Assert.Equal(NoiseCancellation.Standard, applied);
        Assert.Equal(NoiseCancellation.Standard, settings.Current.NoiseCancellation);
        Assert.Equal(
            "High quality noise cancellation was too heavy for this PC, so Qound switched to Standard.",
            messages.Current?.Text);
    }

    [Fact]
    public void Fallback_with_standard_down_ends_at_nc_off_with_Q29_message()
    {
        using var settings = new SettingsStore(tempDir, time);
        settings.Update(s => s with { NoiseCancellation = NoiseCancellation.HighQuality });
        using var messages = new MessageQueue(time);
        NoiseCancellation? applied = null;

        var fallback = new HighQualityFallback(settings, messages, () => false, l => applied = l);
        var result = fallback.Trigger();

        Assert.Equal(NoiseCancellation.Off, result);
        Assert.Equal(NoiseCancellation.Off, applied);
        Assert.Equal(NoiseCancellation.Off, settings.Current.NoiseCancellation);
        Assert.Equal("High quality is down, changed to NC Off.", messages.Current?.Text);
    }
}
