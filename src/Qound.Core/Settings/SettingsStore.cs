using System.Text.Json;
using Qound.Core.Storage;

namespace Qound.Core.Settings;

/// <summary>
/// Reads and writes settings.json in one folder. Writes are atomic (temp file in the same folder, then replace), so a
/// crash never leaves a half-written file. A damaged file is kept as settings.bad.json and the defaults are loaded.
/// Supports debounced saves for continuous slider drags (Q25).
/// </summary>
public sealed class SettingsStore : IDisposable
{
    public const string FileName = "settings.json";
    public const string BadFileName = "settings.bad.json";
    public const string TempFileName = FileName + AtomicFile.TempSuffix;

    /// <summary>Quiet period before <see cref="UpdateDeferred"/> writes to disk (Q25).</summary>
    public static readonly TimeSpan DebounceDelay = TimeSpan.FromMilliseconds(300);

    private readonly object gate = new();
    private readonly ITimer? debounceTimer;
    private QoundSettings current = new();
    private bool pendingSave;
    private bool disposed;

    /// <param name="folder">The folder that holds settings.json. Created on the first save.</param>
    /// <param name="time">Optional clock for debounced saves (defaults to system time).</param>
    public SettingsStore(string folder, TimeProvider? time = null)
    {
        Folder = folder;
        FilePath = Path.Combine(folder, FileName);
        BadFilePath = Path.Combine(folder, BadFileName);
        TempFilePath = Path.Combine(folder, TempFileName);
        debounceTimer = (time ?? TimeProvider.System).CreateTimer(
            _ => OnDebounceElapsed(),
            null,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
    }

    /// <summary>The real Qound data folder: %AppData%\Qound.</summary>
    public static string DefaultFolder => AppPaths.DataFolder;

    /// <summary>A store for the real %AppData%\Qound folder.</summary>
    public static SettingsStore CreateDefault(TimeProvider? time = null) => new(DefaultFolder, time);

    public string Folder { get; }

    public string FilePath { get; }

    public string BadFilePath { get; }

    public string TempFilePath { get; }

    /// <summary>The settings in use now. The defaults until <see cref="Load"/> is called.</summary>
    public QoundSettings Current
    {
        get
        {
            lock (gate)
            {
                return current;
            }
        }
    }

    /// <summary>Raised after a value has changed. Not raised by <see cref="Load"/>.</summary>
    public event EventHandler<SettingsChangedEventArgs>? Changed;

    /// <summary>Raised when a debounced background save fails (e.g. disk full).</summary>
    public event EventHandler<Exception>? DeferredSaveFailed;

    /// <summary>
    /// Loads settings.json into <see cref="Current"/>. A missing file gives the defaults. A damaged file is renamed to
    /// settings.bad.json, the defaults are loaded, and the result carries the message to show.
    /// </summary>
    public SettingsLoadResult Load()
    {
        lock (gate)
        {
            pendingSave = false;
            debounceTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

            if (!File.Exists(FilePath))
            {
                current = new QoundSettings();
                return new SettingsLoadResult(current, null);
            }

            var json = File.ReadAllText(FilePath);
            QoundSettings? loaded;
            try
            {
                loaded = JsonSerializer.Deserialize<QoundSettings>(json, QoundJson.Options);
            }
            catch (JsonException)
            {
                loaded = null;
            }

            if (loaded is null)
            {
                KeepBadFile();
                current = new QoundSettings();
                return new SettingsLoadResult(current, SettingsMessages.Reset);
            }

            current = loaded.Normalize();
            return new SettingsLoadResult(current, null);
        }
    }

    /// <summary>Writes <see cref="Current"/> to settings.json atomically.</summary>
    public void Save()
    {
        lock (gate)
        {
            pendingSave = false;
            debounceTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            Write(current);
        }
    }

    /// <summary>
    /// Changes settings, for example <c>store.Update(s =&gt; s with { PersonalVolume = 80 })</c>. If anything changed,
    /// saves at once and then raises <see cref="Changed"/>. If the save fails, <see cref="Current"/> is not changed and
    /// the error is thrown. Returns true if anything changed.
    /// </summary>
    public bool Update(Func<QoundSettings, QoundSettings> change)
    {
        QoundSettings old;
        QoundSettings updated;
        lock (gate)
        {
            old = current;
            updated = change(old).Normalize();
            if (updated == old)
            {
                return false;
            }

            Write(updated);
            current = updated;
            pendingSave = false;
            debounceTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        Changed?.Invoke(this, new SettingsChangedEventArgs(old, updated));
        return true;
    }

    /// <summary>
    /// Applies a setting change immediately in memory and raises <see cref="Changed"/> at once, then writes to disk
    /// after <see cref="DebounceDelay"/> of quiet (or on <see cref="Flush"/>). Used for continuous slider drags (Q25).
    /// </summary>
    public bool UpdateDeferred(Func<QoundSettings, QoundSettings> change)
    {
        QoundSettings old;
        QoundSettings updated;
        lock (gate)
        {
            old = current;
            updated = change(old).Normalize();
            if (updated == old)
            {
                return false;
            }

            current = updated;
            pendingSave = true;
            if (!disposed)
            {
                debounceTimer?.Change(DebounceDelay, Timeout.InfiniteTimeSpan);
            }
        }

        Changed?.Invoke(this, new SettingsChangedEventArgs(old, updated));
        return true;
    }

    /// <summary>Writes any pending deferred change to disk immediately. Safe to call when nothing is pending.</summary>
    public void Flush()
    {
        lock (gate)
        {
            if (!pendingSave)
            {
                return;
            }

            Write(current);
            pendingSave = false;
            debounceTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            debounceTimer?.Dispose();
        }
    }

    private void OnDebounceElapsed()
    {
        try
        {
            Flush();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeferredSaveFailed?.Invoke(this, ex);
        }
    }

    private void Write(QoundSettings settings) =>
        AtomicFile.WriteAllText(FilePath, JsonSerializer.Serialize(settings.Normalize(), QoundJson.Options));

    private void KeepBadFile()
    {
        try
        {
            File.Move(FilePath, BadFilePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Could not keep a copy; carry on with the defaults. The next save replaces the damaged file.
        }
    }
}
