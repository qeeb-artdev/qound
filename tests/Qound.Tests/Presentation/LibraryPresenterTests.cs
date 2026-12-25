using Qound.Core.Audio;
using Qound.Core.Library;
using Qound.Core.Presentation;
using Qound.Core.Storage;
using Qound.Tests.Library;

namespace Qound.Tests.Presentation;

public sealed class LibraryPresenterTests : LibraryFixture
{
    private readonly MessageQueue messages;
    private readonly List<ClipRequest> played = [];
    private Func<ClipRequest, PlayOutcome> player;

    public LibraryPresenterTests()
    {
        messages = new MessageQueue(Time);
        player = request =>
        {
            played.Add(request);
            return new PlayOutcome(null, PlayError.None, null, false);
        };
    }

    private (LibraryPresenter Presenter, ClipLibrary Library) Create(bool withSpeaker = true)
    {
        var library = LoadedLibrary();
        return (new LibraryPresenter(library, messages, withSpeaker ? r => player(r) : null), library);
    }

    private async Task<(LibraryPresenter Presenter, ClipLibrary Library)> WithClips(params string[] names)
    {
        var (presenter, library) = Create();
        await presenter.ImportAsync(names.Select(n => SourceFile(n + ".mp3")));
        return (presenter, library);
    }

    [Fact]
    public void Empty_library_shows_the_empty_state()
    {
        var (presenter, _) = Create();

        Assert.True(presenter.IsEmpty);
        Assert.Equal("0 sounds", presenter.CountText);
        Assert.Empty(presenter.Visible);
        Assert.Null(presenter.NoMatchText);
        Assert.Null(presenter.AddedNote);
    }

    [Fact]
    public async Task Count_text_singular_plural_and_while_searching()
    {
        var (presenter, _) = await WithClips("Airhorn");
        Assert.Equal("1 sound", presenter.CountText);

        await presenter.ImportAsync([SourceFile("Bruh.mp3"), SourceFile("Sad trombone.mp3")]);
        Assert.Equal("3 sounds", presenter.CountText);

        presenter.SearchText = "tromb";
        Assert.Equal("1 of 3", presenter.CountText);
    }

    [Fact]
    public async Task Search_filters_and_shows_no_match_text()
    {
        var (presenter, _) = await WithClips("Airhorn", "Big HORN", "Laugh");

        presenter.SearchText = "horn";
        Assert.Equal(["Airhorn", "Big HORN"], presenter.Visible.Select(c => c.Name));
        Assert.Null(presenter.NoMatchText);

        presenter.SearchText = " zzz ";
        Assert.Empty(presenter.Visible);
        Assert.Equal("No clips match zzz", presenter.NoMatchText);
        Assert.False(presenter.IsEmpty);
    }

    [Fact]
    public async Task Esc_clears_search()
    {
        var (presenter, _) = await WithClips("A", "B");
        presenter.SearchText = "A";
        var changes = 0;
        presenter.Changed += (_, _) => changes++;

        presenter.ClearSearch();

        Assert.Equal("", presenter.SearchText);
        Assert.Equal(2, presenter.Visible.Count);
        Assert.Equal("2 sounds", presenter.CountText);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task Import_result_gives_added_and_skipped_notes()
    {
        Probe.Fails.Add("broken.wav");
        var (presenter, _) = Create();

        await presenter.ImportAsync([SourceFile("a.mp3"), SourceFile("b.ogg"), SourceFile("notes.txt"), SourceFile("broken.wav")]);

        Assert.Equal("2 sounds added", presenter.AddedNote);
        Assert.Equal("2 files skipped (not a supported sound)", presenter.SkippedNote);
        Assert.Equal(
            [new SkippedFileText("notes.txt", "Not a supported sound"), new SkippedFileText("broken.wav", "Couldn't be read")],
            presenter.SkippedFiles);
        Assert.Null(messages.Current);
    }

    [Fact]
    public async Task Import_error_goes_to_the_message_bar()
    {
        Files.DiskFullOn.Add("b.mp3");
        var (presenter, _) = Create();

        await presenter.ImportAsync([SourceFile("a.mp3"), SourceFile("b.mp3")]);

        Assert.Equal("1 sound added", presenter.AddedNote);
        Assert.Equal("Not enough space to copy b.mp3.", messages.Current?.Text);
        Assert.Equal(MessageKind.Error, messages.Current?.Kind);
    }

    [Fact]
    public async Task Failed_save_shows_changes_not_saved()
    {
        var (presenter, _) = Create();
        BreakSaves();

        await presenter.ImportAsync([SourceFile("a.mp3")]);

        Assert.Null(presenter.AddedNote);
        Assert.Equal(StorageMessages.NotSaved, messages.Current?.Text);
    }

    [Fact]
    public void Rebuilt_library_message_is_shown_at_start()
    {
        Directory.CreateDirectory(Sounds);
        File.WriteAllBytes(Path.Combine(Sounds, "One.mp3"), [1]);
        File.WriteAllText(Path.Combine(Data, LibraryStore.FileName), "{ broken");
        var library = NewLibrary();
        var presenter = new LibraryPresenter(library, messages, null);

        presenter.ShowLoadMessage(library.Load());

        Assert.Equal("Your library was rebuilt because its file was damaged.", messages.Current?.Text);
        Assert.Equal(MessageKind.Info, messages.Current?.Kind);
        Assert.Equal("1 sound", presenter.CountText);
    }

    [Fact]
    public void No_load_message_shows_nothing()
    {
        var library = NewLibrary();
        var presenter = new LibraryPresenter(library, messages, null);

        presenter.ShowLoadMessage(library.Load());

        Assert.Null(messages.Current);
    }

    [Fact]
    public async Task Missing_clip_play_gives_the_file_missing_message()
    {
        var (presenter, library) = await WithClips("Gone");
        var id = library.Clips[0].Id;
        File.Delete(Path.Combine(Sounds, "Gone.mp3"));
        player = _ => new PlayOutcome(null, PlayError.FileMissing, ClipMessages.FileMissing, false);

        presenter.Play(id);

        Assert.Equal("File missing. Remove it or add it again.", messages.Current?.Text);
        Assert.Equal(MessageKind.Error, messages.Current?.Kind);
        Assert.True(library.Clips[0].IsMissing);
    }

    [Fact]
    public async Task Damaged_clip_play_gives_the_cannot_play_message_and_badge()
    {
        var (presenter, library) = await WithClips("Airhorn");
        var id = library.Clips[0].Id;
        player = r => new PlayOutcome(null, PlayError.CannotDecode, ClipMessages.CannotDecode(r.Name), false);

        presenter.Play(id);

        Assert.Equal("Airhorn can't be played. The file may be damaged.", messages.Current?.Text);
        Assert.True(library.Clips[0].CannotPlay);
    }

    [Fact]
    public async Task Successful_play_clears_the_badge_and_passes_clip_id_and_volume()
    {
        var (presenter, library) = await WithClips("Airhorn");
        var clip = library.Clips[0];
        library.SetVolume(clip.Id, 150);
        library.MarkCannotPlay(clip.Id);
        var outputs = new Tests.Audio.FakeOutputs();
        var loader = new Tests.Audio.FakeLoader();
        loader.AddClip(Path.Combine(Sounds, "Airhorn.mp3"), 100, 0.5f);
        using var real = new ClipPlayer(outputs, loader);
        real.Start();
        player = r =>
        {
            played.Add(r);
            return real.Play(r);
        };

        var outcome = presenter.Play(clip.Id);

        Assert.True(outcome!.Started);
        var request = Assert.Single(played);
        Assert.Equal(clip.Id, request.ClipId);
        Assert.Equal(1.5f, request.Volume);
        Assert.Equal(Path.Combine(Sounds, "Airhorn.mp3"), request.Path);
        Assert.False(library.Clips[0].CannotPlay);
        Assert.Null(messages.Current);
    }

    [Fact]
    public async Task No_speaker_shows_the_no_speaker_message()
    {
        var library = LoadedLibrary();
        await library.ImportAsync([SourceFile("a.mp3")]);
        var presenter = new LibraryPresenter(library, messages, null);

        var outcome = presenter.Play(library.Clips[0].Id);

        Assert.Null(outcome);
        Assert.False(presenter.CanPlay);
        Assert.Equal("No speaker found. Plug one in or check Windows sound settings.", messages.Current?.Text);
    }

    [Fact]
    public async Task Import_progress_text()
    {
        var (presenter, _) = Create();
        var seen = new List<string?>();
        presenter.Changed += (_, _) => seen.Add(presenter.ImportProgressText);

        await presenter.ImportAsync([SourceFile("a.mp3"), SourceFile("b.mp3"), SourceFile("c.mp3")]);

        Assert.Contains("Adding 1 of 3", seen);
        Assert.Contains("Adding 3 of 3", seen);
        Assert.Null(presenter.ImportProgressText);
    }

    [Fact]
    public async Task Library_changes_raise_changed()
    {
        var (presenter, library) = await WithClips("A");
        var changes = 0;
        presenter.Changed += (_, _) => changes++;

        library.Rename(library.Clips[0].Id, "B");

        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task Playing_clip_tracks_active_playback_until_finished()
    {
        var (presenter, library) = await WithClips("Airhorn");
        var id = library.Clips[0].Id;
        var outputs = new Tests.Audio.FakeOutputs();
        var loader = new Tests.Audio.FakeLoader();
        loader.AddClip(Path.Combine(Sounds, "Airhorn.mp3"), 48000, 0.5f);
        using var real = new ClipPlayer(outputs, loader);
        real.Start();
        player = r => real.Play(r);

        var playbackEvents = 0;
        presenter.PlaybackChanged += (_, _) => playbackEvents++;

        presenter.Play(id);

        Assert.True(presenter.IsPlaying);
        Assert.Equal(id, presenter.PlayingClipId);
        Assert.Equal("Airhorn", presenter.PlayingClipName);
        Assert.True(presenter.PlayingHasVirtualMic);
        Assert.Equal("0:00 / 0:01", presenter.PlaybackTimeText);
        Assert.Equal(1, playbackEvents);

        outputs.Speaker.Pull(24000);
        outputs.VirtualMic!.Pull(24000);
        Assert.Equal(0.5d, presenter.PlaybackProgress, 2);

        outputs.Speaker.Pull(24000);
        outputs.VirtualMic.Pull(24000);
        outputs.Speaker.Pull(10);
        outputs.VirtualMic.Pull(10);
        Assert.False(presenter.IsPlaying);
        Assert.Null(presenter.PlayingClipId);
        Assert.Equal("", presenter.PlaybackTimeText);
        Assert.Equal(2, playbackEvents);
    }

    [Fact]
    public async Task Stop_all_stops_playing_clips_and_clears_state()
    {
        var (presenter, library) = await WithClips("Airhorn");
        var id = library.Clips[0].Id;
        var outputs = new Tests.Audio.FakeOutputs(virtualMicRate: null);
        var loader = new Tests.Audio.FakeLoader();
        loader.AddClip(Path.Combine(Sounds, "Airhorn.mp3"), 48000, 0.5f);
        using var real = new ClipPlayer(outputs, loader);
        real.Start();
        var wrapped = new LibraryPresenter(library, messages, r => real.Play(r), real.StopAll, real.StopClip);

        wrapped.Play(id);
        Assert.True(wrapped.IsPlaying);
        Assert.False(wrapped.PlayingHasVirtualMic);

        wrapped.StopAll();
        outputs.Speaker.Pull(10);

        Assert.False(wrapped.IsPlaying);
        Assert.Equal(0, real.ActiveCount);
    }

    [Fact]
    public async Task Rename_updates_name_and_keeps_clip_playing()
    {
        var (presenter, library) = await WithClips("Old");
        var id = library.Clips[0].Id;
        var outputs = new Tests.Audio.FakeOutputs();
        var loader = new Tests.Audio.FakeLoader();
        loader.AddClip(Path.Combine(Sounds, "Old.mp3"), 48000, 0.5f);
        using var real = new ClipPlayer(outputs, loader);
        real.Start();
        player = r => real.Play(r);
        presenter.Play(id);

        Assert.False(presenter.Rename(id, "   "));
        Assert.Equal("Old", library.Clips[0].Name);

        Assert.True(presenter.Rename(id, "New name"));
        Assert.Equal("New name", library.Clips[0].Name);
        Assert.True(presenter.IsPlaying);
        Assert.Equal("New name", presenter.PlayingClipName);
    }

    [Fact]
    public async Task Set_volume_and_preview_update_active_playback_and_save()
    {
        var (presenter, library) = await WithClips("Airhorn");
        var id = library.Clips[0].Id;
        var outputs = new Tests.Audio.FakeOutputs();
        var loader = new Tests.Audio.FakeLoader();
        loader.AddClip(Path.Combine(Sounds, "Airhorn.mp3"), 48000, 0.5f);
        using var real = new ClipPlayer(outputs, loader);
        real.Start();
        player = r => real.Play(r);

        var playback = presenter.Play(id)!.Playback!;
        presenter.PreviewVolume(id, 40);
        Assert.Equal(0.4f, playback.Volume, 4);
        Assert.Equal(100, library.Clips[0].VolumePercent);

        Assert.True(presenter.SetVolume(id, 130));
        Assert.Equal(1.3f, playback.Volume, 4);
        Assert.Equal(130, library.Clips[0].VolumePercent);
    }

    [Fact]
    public async Task Move_and_remove_update_library_and_surface_save_errors()
    {
        var (presenter, library) = await WithClips("One", "Two");
        var first = library.Clips[0].Id;

        Assert.True(presenter.Move(first, 1));
        Assert.Equal(["Two", "One"], library.Clips.Select(c => c.Name));

        var outputs = new Tests.Audio.FakeOutputs();
        var loader = new Tests.Audio.FakeLoader();
        loader.AddClip(Path.Combine(Sounds, "One.mp3"), 48000, 0.5f);
        using var real = new ClipPlayer(outputs, loader);
        real.Start();
        var stopped = false;
        var wrapped = new LibraryPresenter(library, messages, r => real.Play(r), real.StopAll, id =>
        {
            stopped = id == first;
            real.StopClip(id);
        });
        wrapped.Play(first);

        Assert.True(wrapped.Remove(first));
        Assert.True(stopped);
        Assert.False(wrapped.IsPlaying);
        Assert.Single(library.Clips);

        BreakSaves();
        Assert.False(wrapped.Rename(library.Clips[0].Id, "Fail"));
        Assert.Equal(StorageMessages.NotSaved, messages.Current?.Text);
    }

    [Fact]
    public async Task Path_for_folder_checks_missing_files()
    {
        var (presenter, library) = await WithClips("Airhorn");
        var id = library.Clips[0].Id;

        Assert.Equal(Path.Combine(Sounds, "Airhorn.mp3"), presenter.PathForFolder(id));

        File.Delete(Path.Combine(Sounds, "Airhorn.mp3"));
        Assert.Null(presenter.PathForFolder(id));
        Assert.Equal(ClipMessages.FileMissing, messages.Current?.Text);
        Assert.True(library.Clips[0].IsMissing);
    }

    [Fact]
    public async Task Set_hotkey_saves_clears_and_surfaces_save_errors()
    {
        var (presenter, library) = await WithClips("Airhorn");
        var id = library.Clips[0].Id;

        Assert.True(presenter.SetHotkey(id, "Num1"));
        Assert.Equal("Num1", library.Clips[0].Hotkey);

        Assert.True(presenter.SetHotkey(id, null));
        Assert.Null(library.Clips[0].Hotkey);

        BreakSaves();
        Assert.False(presenter.SetHotkey(id, "Num2"));
        Assert.Equal(StorageMessages.NotSaved, messages.Current?.Text);
    }
}
