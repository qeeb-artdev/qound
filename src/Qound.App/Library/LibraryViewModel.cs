using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Qound.App.Services;
using Qound.Core.Library;
using Qound.Core.Presentation;

namespace Qound.App.Library;

/// <summary>
/// The Library page. Mirrors <see cref="LibraryPresenter"/> on the UI thread: every presenter change (raised on any
/// thread) is posted through <see cref="UiDispatcher"/>, and several changes in a row make one refresh.
/// </summary>
public sealed partial class LibraryViewModel : ObservableObject
{
    private readonly LibraryPresenter presenter;
    private readonly UiDispatcher ui;
    private readonly Action<Exception> onError;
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

    public LibraryViewModel(LibraryPresenter presenter, UiDispatcher ui, Action<Exception> onError)
    {
        this.presenter = presenter;
        this.ui = ui;
        this.onError = onError;
        presenter.Changed += (_, _) => QueueRefresh();
        Refresh();
    }

    public string Title => "Library";

    /// <summary>The tiles on show, in tile order.</summary>
    public ObservableCollection<ClipTileViewModel> Tiles { get; } = [];

    public string ShowListText => IsSkippedListOpen ? "Hide list" : "Show list";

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

    [RelayCommand]
    private void ClearSearch()
    {
        presenter.ClearSearch();
        OnPropertyChanged(nameof(SearchText));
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
        if (tile is not null)
        {
            presenter.Play(tile.Id);
        }
    }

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

        UpdateTiles(presenter.Visible);
    }

    /// <summary>Keeps tile view models whose clip did not change, so only changed tiles redraw.</summary>
    private void UpdateTiles(IReadOnlyList<Clip> clips)
    {
        var next = new List<ClipTileViewModel>(clips.Count);
        foreach (var clip in clips)
        {
            if (!tilesById.TryGetValue(clip.Id, out var tile) || tile.Clip != clip)
            {
                tile = new ClipTileViewModel(clip);
            }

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
