using Qound.Core.Library;
using Qound.Core.Storage;

namespace Qound.Tests.Library;

public sealed class ClipLibraryImportTests : LibraryFixture
{
    [Fact]
    public async Task Copies_supported_files_and_never_touches_the_original()
    {
        var original = SourceFile("Airhorn.mp3", 42);
        var written = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(original, written);
        var library = LoadedLibrary();

        var result = await Import(library, original);

        Assert.Equal([42, 42, 42, 42], File.ReadAllBytes(original));
        Assert.Equal(written, File.GetLastWriteTimeUtc(original));
        Assert.Equal(["Airhorn.mp3"], SoundFiles());
        Assert.Equal([42, 42, 42, 42], File.ReadAllBytes(Path.Combine(Sounds, "Airhorn.mp3")));
        var clip = Assert.Single(result.Added);
        Assert.Equal(TimeSpan.FromSeconds(2), clip.Duration);
        Assert.Equal(FakeProbe.Wave, clip.Waveform);
        Assert.Equal(Time.GetUtcNow(), clip.AddedAt);
        Assert.Equal("1 sound added", result.AddedNote);
        Assert.Null(result.Error);
    }

    [Fact]
    public async Task Added_clips_are_saved_to_library_json()
    {
        var library = LoadedLibrary();
        await Import(library, SourceFile("A.wav"), SourceFile("B.ogg"));

        var loaded = Store.Load().Clips;

        Assert.Equal(["A", "B"], loaded.Select(c => c.Name));
        Assert.Equal(library.Clips, loaded);
    }

    [Fact]
    public async Task Clip_name_is_the_file_name_without_extension()
    {
        var result = await Import(LoadedLibrary(), SourceFile("Big Laugh.v2.flac"));

        Assert.Equal("Big Laugh.v2", Assert.Single(result.Added).Name);
    }

    [Fact]
    public async Task Unsupported_files_are_skipped_with_the_spec_message()
    {
        var result = await Import(LoadedLibrary(), SourceFile("notes.txt"), SourceFile("cover.jpg"), SourceFile("ok.mp3"));

        Assert.Equal(2, result.Skipped.Count);
        Assert.All(result.Skipped, s => Assert.Equal(SkipReason.NotSupported, s.Reason));
        Assert.Equal("2 files skipped (not a supported sound)", result.SkippedNote);
        Assert.Equal("1 sound added", result.AddedNote);
        Assert.Equal(["ok.mp3"], SoundFiles());
    }

    [Fact]
    public async Task Unreadable_files_are_skipped()
    {
        Probe.Fails.Add("broken.mp3");

        var result = await Import(LoadedLibrary(), SourceFile("broken.mp3"));

        var skipped = Assert.Single(result.Skipped);
        Assert.Equal(SkipReason.Unreadable, skipped.Reason);
        Assert.Equal("1 file skipped (not a supported sound)", result.SkippedNote);
        Assert.Empty(result.Added);
        Assert.Null(result.AddedNote);
        Assert.Empty(SoundFiles());
    }

    [Fact]
    public async Task Locked_source_files_are_skipped_as_unreadable()
    {
        Files.LockedSources.Add("locked.wav");

        var result = await Import(LoadedLibrary(), SourceFile("locked.wav"), SourceFile("fine.wav"));

        Assert.Equal(SkipReason.Unreadable, Assert.Single(result.Skipped).Reason);
        Assert.Equal(["fine.wav"], SoundFiles());
    }

    [Fact]
    public async Task A_path_that_does_not_exist_is_skipped()
    {
        var result = await Import(LoadedLibrary(), Path.Combine(Source, "gone.mp3"));

        Assert.Equal(SkipReason.Unreadable, Assert.Single(result.Skipped).Reason);
    }

    [Fact]
    public async Task Duplicate_is_added_as_name_2_then_name_3()
    {
        var library = LoadedLibrary();
        var file = SourceFile("Airhorn.mp3");

        await Import(library, file);
        await Import(library, file);
        await Import(library, SourceFile(Path.Combine("other", "airhorn.wav")));

        Assert.Equal(["Airhorn", "Airhorn (2)", "airhorn (3)"], library.Clips.Select(c => c.Name));
        Assert.Equal(["Airhorn (2).mp3", "Airhorn.mp3", "airhorn (3).wav"], SoundFiles());
    }

    [Fact]
    public async Task Same_file_twice_in_one_batch_follows_the_duplicate_rule()
    {
        var file = SourceFile("Boom.mp3");

        var result = await Import(LoadedLibrary(), file, file);

        Assert.Equal(["Boom", "Boom (2)"], result.Added.Select(c => c.Name));
    }

    [Fact]
    public async Task A_file_dropped_from_inside_sounds_is_added_as_a_new_copy()
    {
        var library = LoadedLibrary();
        await Import(library, SourceFile("Ding.mp3"));

        var result = await Import(library, Path.Combine(Sounds, "Ding.mp3"));

        Assert.Equal("Ding (2)", Assert.Single(result.Added).Name);
        Assert.Equal(["Ding (2).mp3", "Ding.mp3"], SoundFiles());
    }

    [Fact]
    public async Task A_file_already_in_sounds_but_not_in_the_library_is_not_overwritten()
    {
        Directory.CreateDirectory(Sounds);
        File.WriteAllBytes(Path.Combine(Sounds, "Bell.mp3"), [1]);

        var result = await Import(LoadedLibrary(), SourceFile("Bell.mp3"));

        Assert.Equal("Bell", Assert.Single(result.Added).Name);
        Assert.Equal("Bell (2).mp3", result.Added[0].FileName);
        Assert.Equal([1], File.ReadAllBytes(Path.Combine(Sounds, "Bell.mp3")));
    }

    [Fact]
    public async Task Folder_import_finds_sound_files_in_subfolders_in_path_order()
    {
        SourceFile(Path.Combine("pack", "b.mp3"));
        SourceFile(Path.Combine("pack", "a.wav"));
        SourceFile(Path.Combine("pack", "Sub", "c.ogg"));
        SourceFile(Path.Combine("pack", "readme.txt"));

        var result = await Import(LoadedLibrary(), Path.Combine(Source, "pack"));

        Assert.Equal(["a", "b", "c"], result.Added.Select(c => c.Name));
        Assert.Equal(SkipReason.NotSupported, Assert.Single(result.Skipped).Reason);
    }

    [Fact]
    public async Task Upper_case_extensions_are_accepted()
    {
        var result = await Import(LoadedLibrary(), SourceFile("LOUD.MP3"), SourceFile("Quiet.Wav"));

        Assert.Equal(2, result.Added.Count);
        Assert.Equal(["LOUD.mp3", "Quiet.wav"], SoundFiles());
    }

    [Fact]
    public async Task Disk_full_stops_the_import_keeps_earlier_copies_and_gives_the_spec_message()
    {
        Files.DiskFullOn.Add("2.mp3");
        var library = LoadedLibrary();

        var result = await Import(library, SourceFile("1.mp3"), SourceFile("2.mp3"), SourceFile("3.mp3"));

        Assert.Equal("Not enough space to copy 2.mp3.", result.Error);
        Assert.EndsWith("2.mp3", result.StoppedAt);
        Assert.Equal(["1"], result.Added.Select(c => c.Name));
        Assert.Equal(["1.mp3"], SoundFiles());
        Assert.Equal(["1"], Store.Load().Clips.Select(c => c.Name));
    }

    [Fact]
    public async Task Import_reports_progress()
    {
        var reports = new List<ImportProgress>();
        var progress = new SyncProgress(reports);

        await LoadedLibrary().ImportAsync([SourceFile("a.mp3"), SourceFile("b.mp3")], progress);

        Assert.Equal(
            [new ImportProgress(0, 2, "a.mp3"), new ImportProgress(1, 2, "b.mp3"), new ImportProgress(2, 2, null)],
            reports);
    }

    [Fact]
    public async Task Import_can_be_cancelled_and_keeps_what_was_copied()
    {
        using var cancel = new CancellationTokenSource();
        Files.OnCopy = source =>
        {
            if (Path.GetFileName(source) == "2.mp3")
            {
                cancel.Cancel();
            }
        };
        var library = LoadedLibrary();

        var result = await library.ImportAsync([SourceFile("1.mp3"), SourceFile("2.mp3"), SourceFile("3.mp3")], null, cancel.Token);

        Assert.True(result.Cancelled);
        Assert.Equal(["1"], result.Added.Select(c => c.Name));
        Assert.Equal(["1.mp3"], SoundFiles());
        Assert.Equal(["1"], Store.Load().Clips.Select(c => c.Name));
    }

    [Fact]
    public async Task An_unexpected_error_still_saves_the_clips_already_copied()
    {
        var library = LoadedLibrary();

        // A probe's or copy's own errors count as skipped files, so the unexpected one comes from progress reporting.
        var progress = new SyncProgress([], p => { if (p.CurrentFile == "2.mp3") { throw new InvalidOperationException("ui"); } });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => library.ImportAsync([SourceFile("1.mp3"), SourceFile("2.mp3")], progress));

        Assert.Equal(["1"], Store.Load().Clips.Select(c => c.Name));
        Assert.Equal(["1"], library.Clips.Select(c => c.Name));
    }

    [Fact]
    public async Task A_failed_save_deletes_the_new_copies_and_says_changes_not_saved()
    {
        var library = LoadedLibrary();
        BreakSaves();

        var result = await Import(library, SourceFile("a.mp3"), SourceFile("b.mp3"));

        Assert.Equal(StorageMessages.NotSaved, result.Error);
        Assert.Empty(result.Added);
        Assert.Empty(library.Clips);
        Assert.Empty(SoundFiles());
        Assert.True(File.Exists(Path.Combine(Source, "a.mp3")));
    }

    [Fact]
    public async Task A_second_import_waits_for_the_first()
    {
        var library = LoadedLibrary();
        using var firstStarted = new ManualResetEventSlim();
        using var releaseFirst = new ManualResetEventSlim();
        Probe.OnProbe = path =>
        {
            if (Path.GetFileName(path) == "first.mp3")
            {
                firstStarted.Set();
                releaseFirst.Wait(TimeSpan.FromSeconds(10));
            }
        };

        var first = library.ImportAsync([SourceFile("first.mp3")]);
        Assert.True(firstStarted.Wait(TimeSpan.FromSeconds(10)));
        var second = library.ImportAsync([SourceFile("second.mp3")]);
        await Task.Delay(100);
        Assert.False(second.IsCompleted);
        Assert.DoesNotContain(Probe.Probed, p => p.EndsWith("second.mp3"));

        releaseFirst.Set();
        await Task.WhenAll(first, second);

        Assert.Equal(["first", "second"], library.Clips.Select(c => c.Name));
    }

    [Fact]
    public async Task Long_names_and_odd_characters_are_cleaned_only_in_the_file_name()
    {
        var longName = new string('x', 120);
        var path = SourceFile(longName + ".mp3");

        var result = await Import(LoadedLibrary(), path);

        var clip = Assert.Single(result.Added);
        Assert.Equal(longName, clip.Name);
        Assert.Equal(new string('x', 100) + ".mp3", clip.FileName);
    }

    [Theory]
    [InlineData("a:b", "a_b")]
    [InlineData("what?", "what_")]
    [InlineData("tab\there", "tab_here")]
    [InlineData("CON", "CON_")]
    [InlineData("nul", "nul_")]
    [InlineData("dots...", "dots")]
    [InlineData("   ", "Sound")]
    public void File_stem_is_safe_for_windows(string name, string expected)
    {
        var stem = ClipLibrary.FileStem(name);

        Assert.Equal(expected, stem);
        Assert.True(ClipFileNames.IsPlain(stem + ".mp3"));
    }

    [Fact]
    public void Leftover_part_files_are_removed_on_load()
    {
        Directory.CreateDirectory(Sounds);
        File.WriteAllBytes(Path.Combine(Sounds, "half.mp3.part"), [1]);
        File.WriteAllBytes(Path.Combine(Sounds, "kept.mp3"), [1]);

        LoadedLibrary();

        Assert.Equal(["kept.mp3"], SoundFiles());
    }

    [Fact]
    public async Task Import_raises_changed_once_with_added()
    {
        var library = LoadedLibrary();
        var changes = new List<LibraryChange>();
        library.Changed += (_, e) => changes.Add(e.Change);

        await Import(library, SourceFile("a.mp3"), SourceFile("b.mp3"));

        Assert.Equal([LibraryChange.Added], changes);
    }

    /// <summary>Reports at once on the import thread, unlike Progress&lt;T&gt;, so tests see every report in order.</summary>
    private sealed class SyncProgress(List<ImportProgress> reports, Action<ImportProgress>? also = null) : IProgress<ImportProgress>
    {
        public void Report(ImportProgress value)
        {
            reports.Add(value);
            also?.Invoke(value);
        }
    }
}
