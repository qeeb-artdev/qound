using Qound.Core.Library;
using Qound.Core.Storage;

namespace Qound.Tests.Library;

public sealed class ClipLibraryEditTests : LibraryFixture
{
    private async Task<(ClipLibrary Library, Clip[] Clips)> WithClips(params string[] names)
    {
        var library = LoadedLibrary();
        var result = await library.ImportAsync(names.Select(n => SourceFile(n + ".mp3")));
        return (library, result.Added.ToArray());
    }

    [Fact]
    public async Task Rename_changes_the_name_and_saves()
    {
        var (library, clips) = await WithClips("Old");

        var edit = library.Rename(clips[0].Id, "  New name ");

        Assert.Equal(LibraryEdit.Ok, edit);
        Assert.Equal("New name", library.Clips[0].Name);
        Assert.Equal("New name", Store.Load().Clips[0].Name);
        Assert.Equal("Old.mp3", library.Clips[0].FileName);
        Assert.Equal(["Old.mp3"], SoundFiles());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Rename_to_empty_or_spaces_is_refused_and_keeps_the_old_name(string name)
    {
        var (library, clips) = await WithClips("Keep");

        var edit = library.Rename(clips[0].Id, name);

        Assert.False(edit.Done);
        Assert.Null(edit.Message);
        Assert.Equal("Keep", library.Clips[0].Name);
    }

    [Fact]
    public async Task Two_clips_may_share_a_name_after_rename()
    {
        var (library, clips) = await WithClips("A", "B");

        Assert.True(library.Rename(clips[1].Id, "A").Done);

        Assert.Equal(["A", "A"], library.Clips.Select(c => c.Name));
    }

    [Theory]
    [InlineData(-20, 0)]
    [InlineData(0, 0)]
    [InlineData(80, 80)]
    [InlineData(150, 150)]
    [InlineData(400, 150)]
    public async Task Volume_is_kept_between_0_and_150(int asked, int kept)
    {
        var (library, clips) = await WithClips("V");

        library.SetVolume(clips[0].Id, asked);

        Assert.Equal(kept, library.Clips[0].VolumePercent);
        Assert.Equal(kept, Store.Load().Clips[0].VolumePercent);
    }

    [Fact]
    public async Task Hotkey_is_saved_as_key_chip_text_and_can_be_cleared()
    {
        var (library, clips) = await WithClips("H");

        library.SetHotkey(clips[0].Id, "Ctrl+Num1");
        Assert.Equal("Ctrl+Num1", Store.Load().Clips[0].Hotkey);

        library.SetHotkey(clips[0].Id, null);
        Assert.Null(Store.Load().Clips[0].Hotkey);
    }

    [Fact]
    public async Task Remove_deletes_qounds_copy_and_the_entry()
    {
        var original = SourceFile("Gone.mp3");
        var library = LoadedLibrary();
        var clip = (await library.ImportAsync([original])).Added[0];

        var edit = library.Remove(clip.Id);

        Assert.Equal(LibraryEdit.Ok, edit);
        Assert.Empty(library.Clips);
        Assert.Empty(Store.Load().Clips);
        Assert.Empty(SoundFiles());
        Assert.True(File.Exists(original));
        Assert.Empty(library.DeleteLater);
        Assert.DoesNotContain("deleteLater", File.ReadAllText(Path.Combine(Data, LibraryStore.FileName)));
    }

    [Fact]
    public async Task Remove_raises_removing_before_deleting()
    {
        var (library, clips) = await WithClips("Playing");
        bool? existedDuringEvent = null;
        string? path = null;
        library.Removing += (_, e) =>
        {
            path = e.FullPath;
            existedDuringEvent = File.Exists(e.FullPath);
        };

        library.Remove(clips[0].Id);

        Assert.True(existedDuringEvent);
        Assert.Equal(Path.Combine(Sounds, "Playing.mp3"), path);
    }

    [Fact]
    public async Task Remove_frees_the_hotkey()
    {
        var (library, clips) = await WithClips("K", "L");
        library.SetHotkey(clips[0].Id, "Pause");

        library.Remove(clips[0].Id);

        Assert.DoesNotContain(library.Clips, c => c.Hotkey == "Pause");
        Assert.DoesNotContain(Store.Load().Clips, c => c.Hotkey == "Pause");
    }

    [Fact]
    public async Task A_copy_that_cannot_be_deleted_is_kept_in_delete_later_and_deleted_at_the_next_start()
    {
        var (library, clips) = await WithClips("Locked");
        Files.DeletesFail = true;

        Assert.True(library.Remove(clips[0].Id).Done);

        Assert.Empty(library.Clips);
        Assert.Equal(["Locked.mp3"], library.DeleteLater);
        Assert.Equal(["Locked.mp3"], Store.Load().DeleteLater);
        Assert.Equal(["Locked.mp3"], SoundFiles());

        Files.DeletesFail = false;
        var next = LoadedLibrary();

        Assert.Empty(SoundFiles());
        Assert.Empty(next.DeleteLater);
        Assert.Empty(Store.Load().DeleteLater);
    }

    [Fact]
    public async Task Move_reorders_and_saves()
    {
        var (library, clips) = await WithClips("A", "B", "C");

        Assert.True(library.Move(clips[2].Id, 0).Done);
        Assert.Equal(["C", "A", "B"], library.Clips.Select(c => c.Name));

        library.Move(clips[2].Id, 99);
        Assert.Equal(["A", "B", "C"], Store.Load().Clips.Select(c => c.Name));
    }

    [Fact]
    public async Task A_failed_save_leaves_memory_unchanged()
    {
        var (library, clips) = await WithClips("A", "B");
        var before = library.Clips;
        BreakSaves();

        Assert.Equal(StorageMessages.NotSaved, library.Rename(clips[0].Id, "X").Message);
        Assert.Equal(StorageMessages.NotSaved, library.SetVolume(clips[0].Id, 10).Message);
        Assert.Equal(StorageMessages.NotSaved, library.SetHotkey(clips[0].Id, "F1").Message);
        Assert.Equal(StorageMessages.NotSaved, library.Move(clips[1].Id, 0).Message);
        Assert.Equal(StorageMessages.NotSaved, library.Remove(clips[0].Id).Message);

        Assert.Equal(before, library.Clips);
        Assert.Equal(["A.mp3", "B.mp3"], SoundFiles());
        FixSaves();
        Assert.Equal(before, Store.Load().Clips);
    }

    [Fact]
    public async Task Unknown_clip_is_refused()
    {
        var (library, _) = await WithClips("A");

        Assert.Equal(LibraryEdit.Refused, library.Rename(Guid.NewGuid(), "x"));
        Assert.Equal(LibraryEdit.Refused, library.Remove(Guid.NewGuid()));
        Assert.Null(library.FullPathOf(Guid.NewGuid()));
    }

    [Fact]
    public async Task Cannot_play_flag_is_memory_only()
    {
        var (library, clips) = await WithClips("Bad");
        var changes = new List<LibraryChange>();
        library.Changed += (_, e) => changes.Add(e.Change);

        library.MarkCannotPlay(clips[0].Id);
        Assert.True(library.Clips[0].CannotPlay);
        Assert.False(NewLibrary().Load().Clips[0].CannotPlay);

        library.ClearCannotPlay(clips[0].Id);
        Assert.False(library.Clips[0].CannotPlay);
        Assert.Equal([LibraryChange.StateChanged, LibraryChange.StateChanged], changes);
    }

    [Fact]
    public async Task Full_path_points_into_sounds()
    {
        var (library, clips) = await WithClips("Here");

        Assert.Equal(Path.Combine(Sounds, "Here.mp3"), library.FullPathOf(clips[0].Id));
    }
}
