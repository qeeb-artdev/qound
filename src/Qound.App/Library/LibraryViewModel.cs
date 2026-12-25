using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Qound.App.Services;
using Qound.Core.Hotkeys;
using Qound.Core.Library;
using Qound.Core.Presentation;
using Qound.Core.Settings;
using Qound.Core.Storage;

namespace Qound.App.Library;

/// <summary>
/// The Library page. Mirrors <see cref="LibraryPresenter"/> on the UI thread: every presenter change (raised on any
/// thread) is posted through <see cref="UiDispatcher"/>, and several changes in a row make one refresh.
/// </summary>
public sealed partial class LibraryViewModel : ObservableObject
{
    private readonly LibraryPresenter presenter;
    private readonly SettingsStore settings;
    private readonly MessageQueue messages;
    private readonly HotkeyService hotkeys;
    private readonly UiDispatcher ui;
    private readonly Action<string, string, string, Action> confirmAction;
    private readonly Action<ClipTileViewModel> openHotkeyDialog;
    private readonly Action<Exception> onError;
    private readonly PlaybackTicker ticker;
    private readonly Dictionary<Guid, ClipTileViewModel> tilesById = [];
    private int refreshQueued;

    [ObservableProperty]
    private string countText = "";

    [ObservableProperty]
    private bool isEmpty;

    [ObservableProperty]
    private string? noMatchText;

    [ObservableProperty]
    private string? addedNote;

    [ObservableProperty]
    private string? skippedNote;

    [ObservableProperty]
    private IReadOnlyList<SkippedFileText> skippedFiles = [];

    [ObservableProperty]
    private string? importProgressText;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowListText))]
    private bool isSkippedListOpen;

    [ObservableProperty]
    private bool showStatus;

    [ObservableProperty]
    private bool isPlaying;

    [ObservableProperty]
    private string playingClipName = "";

    [ObservableProperty]
    private string playingRouteText = "";

    [ObservableProperty]
    private double playbackProgress;

    [ObservableProperty]
    private string playingTimeText = "";

    [ObservableProperty]
    private string stopAllKeyText = "";

    public LibraryViewModel(
        LibraryPresenter presenter,
        SettingsStore settings,
        MessageQueue messages,
        HotkeyService hotkeys,
        UiDispatcher ui,
        Action<string, string, string, Action> confirmAction,
        Action<ClipTileViewModel> openHotkeyDialog,
        Action<Exception> onError)
    {
        this.presenter = presenter;
        this.settings = settings;
        this.messages = messages;
        this.hotkeys = hotkeys;
        this.ui = ui;
        this.confirmAction = confirmAction;
        this.openHotkeyDialog = openHotkeyDialog;
        this.onError = onError;
        ticker = ui.CreateTicker(UpdatePlaybackTick);
        this.presenter.Changed += (_, _) => QueueRefresh();
        this.presenter.PlaybackChanged += (_, _) => ui.Post(RefreshPlayback);
        this.settings.Changed += (_, _) => ui.Post(RefreshHotkeySettings);
        this.hotkeys.ConflictedClipsChanged += (_, _) => ui.Post(RefreshConflicts);
        stopAllKeyText = settings.Current.StopAllKey;
        Refresh();
    }

    public bool HotkeysOn
    {
        get => settings.Current.HotkeysOn;
        set
        {
            if (settings.Current.HotkeysOn == value)
            {
                return;
            }

            try
            {
                settings.Update(s => s with { HotkeysOn = value });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                messages.ShowError(StorageMessages.NotSaved);
                onError(ex);
            }

            OnPropertyChanged();
        }
    }

    public string Title => "Library";

    /// <summary>The tiles on show, in tile order.</summary>
    public ObservableCollection<ClipTileViewModel> Tiles { get; } = [];

    public string ShowListText => IsSkippedListOpen ? "Hide list" : "Show list";

    public bool CanReorder => !presenter.IsSearching;

    /// <summary>The search box. Filters as the user types.</summary>
    public string SearchText
    {
        get => presenter.SearchText;
        set
        {
            if (presenter.SearchText != value)
            {
                presenter.SearchText = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanReorder));
            }
        }
    }

    /// <summary>Adds dropped files and folders. The copying runs off the UI thread.</summary>
    public async void Import(IReadOnlyList<string> paths)
    {
        try
        {
            IsSkippedListOpen = false;
            await presenter.ImportAsync(paths);
        }
        catch (Exception ex)
        {
            onError(ex);
        }
    }

    public void CommitRename(ClipTileViewModel tile)
    {
        if (!tile.IsRenaming)
        {
            return;
        }

        tile.IsRenaming = false;
        if (!presenter.Rename(tile.Id, tile.DraftName))
        {
            tile.DraftName = tile.Name;
        }
    }

    public void CancelRename(ClipTileViewModel tile)
    {
        if (!tile.IsRenaming)
        {
            return;
        }

        tile.IsRenaming = false;
        tile.DraftName = tile.Name;
    }

    public void PreviewVolume(ClipTileViewModel tile) =>
        presenter.PreviewVolume(tile.Id, tile.VolumePercent);

    public void CommitVolume(ClipTileViewModel tile)
    {
        if (tile.VolumePercent != tile.Clip.VolumePercent)
        {
            presenter.SetVolume(tile.Id, tile.VolumePercent);
        }
    }

    public void MoveTile(ClipTileViewModel source, ClipTileViewModel target)
    {
        if (!CanReorder || source.Id == target.Id)
        {
            return;
        }

        var targetIndex = Tiles.IndexOf(target);
        if (targetIndex >= 0)
        {
            presenter.Move(source.Id, targetIndex);
        }
    }

    public void ClearDropTargets()
    {
        foreach (var tile in Tiles)
        {
            tile.IsDropTarget = false;
        }
    }

    [RelayCommand]
    private void ClearSearch()
    {
        presenter.ClearSearch();
        OnPropertyChanged(nameof(SearchText));
        OnPropertyChanged(nameof(CanReorder));
    }

    [RelayCommand]
    private void AddSounds()
    {
        var picker = new OpenFileDialog
        {
            Title = "Add sounds",
            Multiselect = true,
            Filter = "Sounds (*.mp3;*.wav;*.ogg;*.flac)|*.mp3;*.wav;*.ogg;*.flac",
        };
        if (picker.ShowDialog() == true)
        {
            Import(picker.FileNames);
        }
    }

    [RelayCommand]
    private void Play(ClipTileViewModel? tile)
    {
        if (tile is not null && !tile.IsRenaming)
        {
            presenter.Play(tile.Id);
        }
    }

    [RelayCommand]
    private void SetHotkey(ClipTileViewModel? tile)
    {
        if (tile is not null)
        {
            openHotkeyDialog(tile);
        }
    }

    [RelayCommand]
    private void BeginRename(ClipTileViewModel? tile)
    {
        if (tile is null)
        {
            return;
        }

        foreach (var other in Tiles)
        {
            if (other.IsRenaming && other != tile)
            {
                CancelRename(other);
            }
        }

        tile.DraftName = tile.Name;
        tile.IsRenaming = true;
    }

    [RelayCommand]
    private void ShowInFolder(ClipTileViewModel? tile)
    {
        if (tile is null || presenter.PathForFolder(tile.Id) is not { } path)
        {
            return;
        }

        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
    }

    [RelayCommand]
    private void RequestRemove(ClipTileViewModel? tile)
    {
        if (tile is null)
        {
            return;
        }

        confirmAction("Remove sound", LibraryMessages.ConfirmRemove(tile.Name), "Remove", () => presenter.Remove(tile.Id));
    }

    [RelayCommand]
    private void StopAll() => presenter.StopAll();

    [RelayCommand]
    private void ToggleSkippedList() => IsSkippedListOpen = !IsSkippedListOpen;

    private void QueueRefresh()
    {
        if (Interlocked.Exchange(ref refreshQueued, 1) == 0)
        {
            ui.Post(() =>
            {
                Volatile.Write(ref refreshQueued, 0);
                Refresh();
            });
        }
    }

    private void Refresh()
    {
        CountText = presenter.CountText;
        IsEmpty = presenter.IsEmpty;
        NoMatchText = presenter.NoMatchText;
        AddedNote = presenter.AddedNote;
        SkippedNote = presenter.SkippedNote;
        SkippedFiles = presenter.SkippedFiles;
        ImportProgressText = presenter.ImportProgressText;
        ShowStatus = AddedNote is not null || SkippedNote is not null || ImportProgressText is not null;
        if (SkippedNote is null)
        {
            IsSkippedListOpen = false;
        }

        OnPropertyChanged(nameof(CanReorder));
        UpdateTiles(presenter.Visible);
        RefreshPlayback();
    }

    private void RefreshPlayback()
    {
        var playing = presenter.IsPlaying;
        IsPlaying = playing;
        ticker.SetRunning(playing);
        UpdatePlaybackTick();
    }

    private void UpdatePlaybackTick()
    {
        var playingId = presenter.PlayingClipId;
        var progress = presenter.PlaybackProgress;
        var timeText = presenter.PlaybackTimeText;
        var playing = presenter.IsPlaying;

        if (playing)
        {
            PlayingClipName = presenter.PlayingClipName ?? "";
            PlayingRouteText = presenter.PlayingHasVirtualMic ? "to you + your mic" : "to you";
            PlaybackProgress = progress;
            PlayingTimeText = timeText;
        }
        else
        {
            IsPlaying = false;
            PlayingClipName = "";
            PlayingRouteText = "";
            PlaybackProgress = 0d;
            PlayingTimeText = "";
            ticker.SetRunning(false);
        }

        foreach (var tile in Tiles)
        {
            var isTilePlaying = playing && playingId == tile.Id;
            tile.UpdatePlayback(isTilePlaying, progress, timeText);
        }
    }

    private void RefreshHotkeySettings()
    {
        StopAllKeyText = settings.Current.StopAllKey;
        OnPropertyChanged(nameof(HotkeysOn));
    }

    private void RefreshConflicts()
    {
        var conflicted = hotkeys.ConflictedClipIds;
        foreach (var tile in Tiles)
        {
            tile.IsHotkeyConflicted = conflicted.Contains(tile.Id);
        }
    }

    /// <summary>Keeps tile view models whose clip did not change, so only changed tiles redraw.</summary>
    private void UpdateTiles(IReadOnlyList<Clip> clips)
    {
        var conflicted = hotkeys.ConflictedClipIds;
        var next = new List<ClipTileViewModel>(clips.Count);
        foreach (var clip in clips)
        {
            if (!tilesById.TryGetValue(clip.Id, out var tile) || tile.Clip != clip)
            {
                tile = new ClipTileViewModel(clip);
            }

            tile.IsHotkeyConflicted = conflicted.Contains(clip.Id);
            next.Add(tile);
        }

        tilesById.Clear();
        foreach (var tile in next)
        {
            tilesById[tile.Id] = tile;
        }

        if (next.SequenceEqual(Tiles))
        {
            return;
        }

        Tiles.Clear();
        foreach (var tile in next)
        {
            Tiles.Add(tile);
        }
    }
}
