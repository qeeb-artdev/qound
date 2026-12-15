using System.Text;
using Qound.Core.Storage;

namespace Qound.Tests.Storage;

/// <summary>Every test uses its own temp folder, deleted afterwards.</summary>
public sealed class AtomicFileTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "qound-atomic-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private string FilePath => Path.Combine(folder, "data.json");

    private string[] FileNames() => Directory.GetFiles(folder).Select(Path.GetFileName).OfType<string>().ToArray();

    [Fact]
    public void Write_creates_the_file_and_its_folder()
    {
        AtomicFile.WriteAllText(FilePath, "first");

        Assert.Equal("first", File.ReadAllText(FilePath));
        Assert.Equal(["data.json"], FileNames());
    }

    [Fact]
    public void Write_replaces_the_file_and_leaves_no_temp_file()
    {
        AtomicFile.WriteAllText(FilePath, "old");

        AtomicFile.WriteAllText(FilePath, "new");

        Assert.Equal("new", File.ReadAllText(FilePath));
        Assert.Equal(["data.json"], FileNames());
    }

    [Fact]
    public void Failed_write_keeps_the_old_file()
    {
        AtomicFile.WriteAllText(FilePath, "old");
        // A folder where the temp file goes makes the write fail, on any OS.
        Directory.CreateDirectory(AtomicFile.TempPathFor(FilePath));

        Assert.ThrowsAny<Exception>(() => AtomicFile.WriteAllText(FilePath, "new"));

        Assert.Equal("old", File.ReadAllText(FilePath));
        Assert.Equal(["data.json"], FileNames());
    }

    [Fact]
    public void A_stale_temp_file_from_a_crash_is_overwritten_and_removed()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(AtomicFile.TempPathFor(FilePath), "half writ");

        AtomicFile.WriteAllText(FilePath, "whole");

        Assert.Equal("whole", File.ReadAllText(FilePath));
        Assert.Equal(["data.json"], FileNames());
    }

    [Fact]
    public void Text_is_written_as_utf8_without_a_byte_order_mark()
    {
        AtomicFile.WriteAllText(FilePath, "Café ✓");

        var bytes = File.ReadAllBytes(FilePath);

        Assert.Equal(Encoding.UTF8.GetBytes("Café ✓"), bytes);
    }

    [Fact]
    public void Temp_file_sits_next_to_the_file()
    {
        Assert.Equal(FilePath + ".tmp", AtomicFile.TempPathFor(FilePath));
    }
}
