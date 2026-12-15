using Microsoft.Extensions.Time.Testing;
using Qound.Core.Logging;

namespace Qound.Tests.Logging;

/// <summary>Every test uses its own temp folder, deleted afterwards.</summary>
public sealed class FileLogTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 10, 15, 0, 123, TimeSpan.Zero);

    private readonly string folder = Path.Combine(Path.GetTempPath(), "qound-logs-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider time = new(Start);

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
        else if (File.Exists(folder))
        {
            File.Delete(folder);
        }
    }

    private FileLog NewLog() => new(folder, time);

    private string[] FileNames() =>
        Directory.GetFiles(folder).Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal).ToArray();

    private void CreateFiles(params string[] names)
    {
        Directory.CreateDirectory(folder);
        foreach (var name in names)
        {
            File.WriteAllText(Path.Combine(folder, name), "old");
        }
    }

    [Fact]
    public void Info_line_has_the_utc_time_level_and_text()
    {
        NewLog().Info("Qound 0.1.0 started. Playback devices 7.");

        var text = File.ReadAllText(Path.Combine(folder, "qound-2026-12-16.log"));

        Assert.Equal("2026-12-16T10:15:00.123Z INFO Qound 0.1.0 started. Playback devices 7." + Environment.NewLine, text);
    }

    [Fact]
    public void Error_line_adds_the_error_type_message_and_stack_trace()
    {
        Exception error;
        try
        {
            throw new IOException("There is not enough space on the disk.");
        }
        catch (IOException ex)
        {
            error = ex;
        }

        NewLog().Error("Settings could not be saved.", error);

        var lines = File.ReadAllLines(Path.Combine(folder, "qound-2026-12-16.log"));
        Assert.Equal("2026-12-16T10:15:00.123Z ERROR Settings could not be saved. | System.IO.IOException: There is not enough space on the disk.", lines[0]);
        Assert.True(lines.Length > 1);
        Assert.All(lines.Skip(1), line => Assert.StartsWith("    at ", line));
    }

    [Fact]
    public void Line_breaks_in_the_text_never_start_a_new_entry()
    {
        NewLog().Info("one\r\ntwo\nthree");

        var lines = File.ReadAllLines(Path.Combine(folder, "qound-2026-12-16.log"));

        Assert.Equal(["2026-12-16T10:15:00.123Z INFO one two three"], lines);
    }

    [Fact]
    public void Lines_are_added_to_the_day_file()
    {
        var log = NewLog();
        log.Info("first");
        time.Advance(TimeSpan.FromMinutes(1));
        log.Info("second");

        var lines = File.ReadAllLines(Path.Combine(folder, "qound-2026-12-16.log"));

        Assert.Equal(2, lines.Length);
        Assert.EndsWith("first", lines[0]);
        Assert.EndsWith("second", lines[1]);
    }

    [Fact]
    public void A_new_utc_day_starts_a_new_file()
    {
        var log = NewLog();
        log.Info("before midnight");
        time.Advance(TimeSpan.FromHours(14));
        log.Info("after midnight");

        Assert.Equal(["qound-2026-12-16.log", "qound-2026-12-17.log"], FileNames());
    }

    [Fact]
    public void Files_older_than_7_days_are_deleted_and_the_rest_kept()
    {
        CreateFiles(
            "qound-2026-12-01.log",
            "qound-2026-12-09.log",
            "qound-2026-12-10.log",
            "qound-2026-12-15.log",
            "qound-2026-12-16.log",
            "qound-not-a-date.log",
            "notes.txt");

        NewLog().DeleteOldFiles();

        Assert.Equal(
            ["notes.txt", "qound-2026-12-10.log", "qound-2026-12-15.log", "qound-2026-12-16.log", "qound-not-a-date.log"],
            FileNames());
    }

    [Fact]
    public void Deleting_old_files_with_no_folder_does_nothing()
    {
        NewLog().DeleteOldFiles();

        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public void A_failed_write_never_throws()
    {
        // A file where the logs folder should be makes every write fail.
        File.WriteAllText(folder, "in the way");
        var log = NewLog();

        log.Info("dropped");
        log.Error("dropped too", new InvalidOperationException("x"));
        log.DeleteOldFiles();

        Assert.Equal("in the way", File.ReadAllText(folder));
    }
}
