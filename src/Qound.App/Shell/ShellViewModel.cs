using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Qound.App.Dialogs;
using Qound.App.Services;
using Qound.Core.Presentation;

namespace Qound.App.Shell;

/// <summary>The main window: navigation, the page on show, the message bar and the status card.</summary>
public sealed partial class ShellViewModel : ObservableObject
{
    [ObservableProperty]
    private NavItemViewModel selectedNavItem;

    [ObservableProperty]
    private object? activeDialog;

    [ObservableProperty]
    private bool areHotkeysOff;

    public ShellViewModel(
        MessageQueue messages,
        UiDispatcher ui,
        StatusCardText statusCard,
        object libraryPage,
        bool hotkeysOn = true,
        Action? openDevicesDialog = null)
    {
        var mixerPage = openDevicesDialog is not null
            ? new PlaceholderPageViewModel("Mixer", "Change devices", openDevicesDialog)
            : new PlaceholderPageViewModel("Mixer");

        NavItems =
        [
            new NavItemViewModel("Library", Icon("Icon.Library"), libraryPage),
            new NavItemViewModel("Mixer", Icon("Icon.Mixer"), mixerPage),
            new NavItemViewModel("Settings", Icon("Icon.Settings")),
        ];
        selectedNavItem = NavItems[0];
        areHotkeysOff = !hotkeysOn;
        MessageBar = new MessageBarViewModel(messages, ui);
        StatusCard = new StatusCardViewModel(statusCard);
    }

    /// <summary>Library, Mixer and Settings. There is no Routing page.</summary>
    public ObservableCollection<NavItemViewModel> NavItems { get; }

    public MessageBarViewModel MessageBar { get; }

    public StatusCardViewModel StatusCard { get; }

    public void ShowConfirm(string title, string message, string confirmLabel, Action onConfirm) =>
        ActiveDialog = new ConfirmDialogViewModel(title, message, confirmLabel, onConfirm, CloseDialog);

    public void ShowDialog(object dialog) => ActiveDialog = dialog;

    public void CloseDialog() => ActiveDialog = null;

    private static Geometry Icon(string key) => (Geometry)Application.Current.FindResource(key);
}

/// <summary>One sidebar item and the page it opens. A page that isn't built yet is a placeholder.</summary>
public sealed class NavItemViewModel(string title, Geometry icon, object? page = null)
{
    public string Title { get; } = title;

    public Geometry Icon { get; } = icon;

    public object Page { get; } = page ?? new PlaceholderPageViewModel(title);
}

/// <summary>A page that isn't built yet: its title, one line saying so, and an optional action button.</summary>
public sealed class PlaceholderPageViewModel(string title, string? actionLabel = null, Action? action = null)
{
    public string Title { get; } = title;

    public string Note => "This page isn't built yet.";

    public string? ActionLabel { get; } = actionLabel;

    public ICommand? ActionCommand { get; } = action is not null ? new RelayCommand(action) : null;
}

/// <summary>The sidebar status card, from <see cref="StatusCardText"/> in Core.</summary>
public sealed partial class StatusCardViewModel : ObservableObject
{
    [ObservableProperty]
    private StatusCardText text;

    public StatusCardViewModel(StatusCardText text) => this.text = text;
}
