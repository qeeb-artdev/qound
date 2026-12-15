using Qound.Core.Settings;

namespace Qound.Tests.Settings;

/// <summary>Every test uses its own temp folder, deleted afterwards.</summary>
public sealed class WindowBoundsTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "qound-bounds-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private void WriteSettings(string text)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, SettingsStore.FileName), text);
    }

    [Fact]
    public void Default_is_1120_by_700_centred_and_not_maximized()
    {
        var bounds = new QoundSettings().WindowBounds;

        Assert.Null(bounds.Left);
        Assert.Null(bounds.Top);
        Assert.Equal(1120, bounds.Width);
        Assert.Equal(700, bounds.Height);
        Assert.False(bounds.Maximized);
    }

    [Fact]
    public void Round_trip_keeps_every_value()
    {
        var saved = new WindowBounds { Left = -1500.5, Top = 40, Width = 1300, Height = 820, Maximized = true };

        new SettingsStore(folder).Update(s => s with { WindowBounds = saved });
        var loaded = new SettingsStore(folder).Load();

        Assert.Null(loaded.Message);
        Assert.Equal(saved, loaded.Settings.WindowBounds);
    }

    [Fact]
    public void Older_file_without_window_bounds_gets_the_default()
    {
        WriteSettings("""{ "version": 1, "personalVolume": 30 }""");

        Assert.Equal(new WindowBounds(), new SettingsStore(folder).Load().Settings.WindowBounds);
    }

    [Fact]
    public void Null_window_bounds_in_the_file_gets_the_default()
    {
        WriteSettings("""{ "windowBounds": null }""");

        var result = new SettingsStore(folder).Load();

        Assert.Null(result.Message);
        Assert.Equal(new WindowBounds(), result.Settings.WindowBounds);
    }

    [Fact]
    public void Size_under_the_minimum_is_raised_on_load()
    {
        WriteSettings("""{ "windowBounds": { "left": 10, "top": 20, "width": 300, "height": 100 } }""");

        var bounds = new SettingsStore(folder).Load().Settings.WindowBounds;

        Assert.Equal(new WindowBounds { Left = 10, Top = 20, Width = 900, Height = 600 }, bounds);
    }

    [Fact]
    public void Broken_numbers_become_centred_and_the_default_size()
    {
        var bounds = new WindowBounds { Left = double.NaN, Top = double.PositiveInfinity, Width = double.NaN, Height = double.NegativeInfinity }.Normalize();

        Assert.Equal(new WindowBounds(), bounds);
    }
}
