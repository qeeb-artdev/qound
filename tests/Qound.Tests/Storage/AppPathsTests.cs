using Qound.Core.Library;
using Qound.Core.Settings;
using Qound.Core.Storage;

namespace Qound.Tests.Storage;

public sealed class AppPathsTests
{
    private static readonly string Data =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Qound");

    [Fact]
    public void Everything_lives_under_Qound_in_AppData()
    {
        Assert.Equal(Data, AppPaths.DataFolder);
        Assert.Equal(Path.Combine(Data, "Sounds"), AppPaths.SoundsFolder);
        Assert.Equal(Path.Combine(Data, "settings.json"), AppPaths.SettingsFile);
        Assert.Equal(Path.Combine(Data, "library.json"), AppPaths.LibraryFile);
        Assert.Equal(Path.Combine(Data, "logs"), AppPaths.LogsFolder);
        Assert.Equal(Path.Combine(Data, "cache"), AppPaths.CacheFolder);
    }

    [Fact]
    public void Stores_use_the_data_folder()
    {
        Assert.Equal(AppPaths.DataFolder, SettingsStore.DefaultFolder);
        Assert.Equal(AppPaths.DataFolder, LibraryStore.CreateDefault().Folder);
        Assert.Equal(AppPaths.SoundsFolder, LibraryStore.CreateDefault().SoundsFolder);
    }
}
