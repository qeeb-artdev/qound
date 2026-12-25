using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Qound.Core.Lifecycle;

namespace Qound.App.Shell;

/// <summary>View model for the first-close dialog (frame 18, Q26).</summary>
public sealed partial class CloseToTrayDialogViewModel : ObservableObject
{
    private readonly Action<CloseDialogChoice, bool> onChoice;
    private readonly Action onClose;

    [ObservableProperty]
    private bool dontShowAgain;

    public CloseToTrayDialogViewModel(Action<CloseDialogChoice, bool> onChoice, Action onClose)
    {
        this.onChoice = onChoice;
        this.onClose = onClose;
    }

    public string Title => "Qound is still running";

    public string Message => "Qound is in the tray icon on the taskbar, running in the background.";

    [RelayCommand]
    private void GotIt()
    {
        onClose();
        onChoice(CloseDialogChoice.GotIt, DontShowAgain);
    }

    [RelayCommand]
    private void QuitInstead()
    {
        onClose();
        onChoice(CloseDialogChoice.QuitInstead, DontShowAgain);
    }

    [RelayCommand]
    private void Cancel() => onClose();
}
