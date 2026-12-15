using Qound.Core.Library;
using Qound.Core.Settings;

namespace Qound.Core.Storage;

/// <summary>Where Qound keeps its data: everything lives under %AppData%\Qound.</summary>
public static class AppPaths
{
    /// <summary>The folder inside the data folder that holds Qound's copies of the user's sounds.</summary>
    public const string SoundsFolderName = "Sounds";

    /// <summary>The folder inside the data folder that holds the rolling logs.</summary>
    public const string LogsFolderName = "logs";

    /// <summary>The folder inside the data folder that holds the cache.</summary>
    public const string CacheFolderName = "cache";

    /// <summary>%AppData%\Qound.</summary>
    public static string DataFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppInfo.ProductName);

    /// <summary>%AppData%\Qound\Sounds.</summary>
    public static string SoundsFolder => Path.Combine(DataFolder, SoundsFolderName);

    /// <summary>%AppData%\Qound\settings.json.</summary>
    public static string SettingsFile => Path.Combine(DataFolder, SettingsStore.FileName);

    /// <summary>%AppData%\Qound\library.json.</summary>
    public static string LibraryFile => Path.Combine(DataFolder, LibraryStore.FileName);

    /// <summary>%AppData%\Qound\logs.</summary>
    public static string LogsFolder => Path.Combine(DataFolder, LogsFolderName);

    /// <summary>%AppData%\Qound\cache.</summary>
    public static string CacheFolder => Path.Combine(DataFolder, CacheFolderName);
}
