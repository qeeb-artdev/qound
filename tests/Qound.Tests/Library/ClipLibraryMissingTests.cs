using System.Text.Json;
using Qound.Core.Library;

namespace Qound.Tests.Library;

public sealed class ClipLibraryMissingTests : LibraryFixture
{
    [Fact]
    public async Task Missing_copy_is_flagged_on_load()
    {
        var library = LoadedLibrary();
        await library.ImportAsync([SourceFile("Here.mp3"), SourceFile("Gone.mp3")]);
        File.Delete(Path.Combine(Sounds, "Gone.mp3"));

        var next = LoadedLibrary();

        Assert.Equal([false, true], next.Clips.Select(c => c.IsMissing));
        Assert.DoesNotContain("isMissing", File.ReadAllText(Path.Combine(Data, LibraryStore.FileName)), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RefreshMissing_picks_up_a_file_deleted_later()
    {
        var library = LoadedLibrary();
        await library.ImportAsync([SourceFile("Later.mp3")]);
        Assert.False(library.RefreshMissing());

        File.Delete(Path.Combine(Sounds, "Later.mp3"));

        Assert.True(library.RefreshMissing());
        Assert.True(library.Clips[0].IsMissing);
    }

    [Fact]
    public async Task Rebuilt_clips_are_probed_in_the_background_and_saved()
    {
        Directory.CreateDirectory(Sounds);
        File.WriteAllBytes(Path.Combine(Sounds, "One.mp3"), [1]);
        File.WriteAllBytes(Path.Combine(Sounds, "Two.wav"), [1]);
        File.WriteAllText(Path.Combine(Data, LibraryStore.FileName), "{ not json");
        Probe.Durations["Two.wav"] = TimeSpan.FromMinutes(11);
        Probe.Fails.Add("One.mp3");
        var library = NewLibrary();

        var loaded = library.Load();
        Assert.True(loaded.WasRebuilt);
        Assert.All(library.Clips, c => Assert.Null(c.Duration));

        var filled = await library.ProbeUnknownAsync();

        Assert.Equal(1, filled);
        var two = library.Clips.Single(c => c.Name == "Two");
        Assert.Equal(TimeSpan.FromMinutes(11), two.Duration);
        Assert.True(two.IsLong);
        Assert.True(library.Clips.Single(c => c.Name == "One").CannotPlay);
        Assert.Equal(TimeSpan.FromMinutes(11), Store.Load().Clips.Single(c => c.Name == "Two").Duration);
    }

    [Fact]
    public void Hostile_delete_later_names_are_never_deleted()
    {
        var outside = Path.Combine(Root, "precious.mp3");
        Directory.CreateDirectory(Root);
        File.WriteAllBytes(outside, [9]);
        Directory.CreateDirectory(Sounds);
        File.WriteAllBytes(Path.Combine(Sounds, "old.mp3"), [1]);
        var json = JsonSerializer.Serialize(new
        {
            version = 1,
            clips = Array.Empty<object>(),
            deleteLater = new[] { @"..\..\precious.mp3", "../precious.mp3", outside, "C:precious.mp3", "NUL", "old.mp3" },
        });
        File.WriteAllText(Path.Combine(Data, LibraryStore.FileName), json);

        var library = LoadedLibrary();

        Assert.True(File.Exists(outside));
        Assert.False(File.Exists(Path.Combine(Sounds, "old.mp3")));
        Assert.All(Files.Deleted, p => Assert.Equal(Sounds, Path.GetDirectoryName(p)));
        Assert.Empty(library.DeleteLater);
    }

    [Fact]
    public void Delete_later_never_deletes_a_file_a_clip_still_uses()
    {
        Directory.CreateDirectory(Sounds);
        File.WriteAllBytes(Path.Combine(Sounds, "used.mp3"), [1]);
        var json = JsonSerializer.Serialize(new
        {
            version = 1,
            clips = new[] { new { name = "Used", fileName = "used.mp3" } },
            deleteLater = new[] { "USED.mp3" },
        });
        File.WriteAllText(Path.Combine(Data, LibraryStore.FileName), json);

        LoadedLibrary();

        Assert.True(File.Exists(Path.Combine(Sounds, "used.mp3")));
    }
}
