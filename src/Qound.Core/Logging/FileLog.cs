using System.Globalization;

namespace Qound.Core.Logging;

/// <summary>Where Qound writes its log lines.</summary>
public interface ILog
{
    void Info(string message);

    void Error(string message, Exception? error = null);
}

/// <summary>
/// A small log in one folder: one file per day (qound-2026-12-16.log, by UTC date), kept for 7 days. Each line is the
/// UTC time, INFO or ERROR, and the text; an error adds its type, message and stack trace. Writing never throws.
/// </summary>
/// <remarks>
/// Log only numbers, states and error text. Never audio, keystrokes, clip names or anything else the user made.
/// </remarks>
public sealed class FileLog : ILog
{
    /// <summary>How many days of files are kept, today included.</summary>
    public const int DaysKept = 7;

    private const string Prefix = "qound-";
    private const string Extension = ".log";
    private const string DateFormat = "yyyy-MM-dd";

    private readonly TimeProvider time;
    private readonly object gate = new();

    /// <param name="folder">The logs folder, created on the first write.</param>
    /// <param name="time">The clock for line times, file names and age.</param>
    public FileLog(string folder, TimeProvider time)
    {
        Folder = folder;
        this.time = time;
    }

    public string Folder { get; }

    /// <summary>The file for a UTC date.</summary>
    public string FilePathFor(DateOnly utcDate) =>
        Path.Combine(Folder, Prefix + utcDate.ToString(DateFormat, CultureInfo.InvariantCulture) + Extension);

    public void Info(string message) => Write("INFO", message, null);

    public void Error(string message, Exception? error = null) => Write("ERROR", message, error);

    /// <summary>Deletes log files older than <see cref="DaysKept"/> days, judged by the date in their name.</summary>
    public void DeleteOldFiles()
    {
        lock (gate)
        {
            try
            {
                if (!Directory.Exists(Folder))
                {
                    return;
                }

                var oldestKept = Today().AddDays(-(DaysKept - 1));
                foreach (var path in Directory.EnumerateFiles(Folder, Prefix + "*" + Extension))
                {
                    var name = Path.GetFileNameWithoutExtension(path);
                    if (DateOnly.TryParseExact(name[Prefix.Length..], DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                        && date < oldestKept)
                    {
                        File.Delete(path);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // An old log that can't be deleted now is tried again at the next start.
            }
        }
    }

    /// <summary>One line, or several for an error with a stack trace. Line breaks in the text become spaces.</summary>
    public static string FormatEntry(DateTimeOffset utcTime, string level, string message, Exception? error)
    {
        var line = utcTime.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)
            + " " + level + " " + OneLine(message);
        if (error is not null)
        {
            line += " | " + error.GetType().FullName + ": " + OneLine(error.Message);
            if (error.StackTrace is { } stack)
            {
                foreach (var frame in stack.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    line += Environment.NewLine + "    " + frame;
                }
            }
        }

        return line + Environment.NewLine;
    }

    private static string OneLine(string text) => text.ReplaceLineEndings(" ");

    private DateOnly Today() => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    private void Write(string level, string message, Exception? error)
    {
        var now = time.GetUtcNow();
        var entry = FormatEntry(now, level, message, error);
        lock (gate)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.AppendAllText(FilePathFor(DateOnly.FromDateTime(now.UtcDateTime)), entry);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Logging must never stop Qound; the line is dropped.
            }
        }
    }
}
