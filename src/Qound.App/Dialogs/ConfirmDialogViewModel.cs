using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Qound.App.Dialogs;

/// <summary>A centred confirmation dialog shown over Overlay.Dim in MainWindow.</summary>
public sealed partial class ConfirmDialogViewModel : ObservableObject
{
    private readonly Action onConfirm;
    private readonly Action onClose;

    public ConfirmDialogViewModel(string title, string message, string confirmLabel, Action onConfirm, Action onClose)
    {
        Title = title;
        Message = message;
        ConfirmLabel = confirmLabel;
        this.onConfirm = onConfirm;
        this.onClose = onClose;
    }

    public string Title { get; }

    public string Message { get; }

    public string ConfirmLabel { get; }

    [RelayCommand]
    private void Confirm()
    {
        onClose();
        onConfirm();
    }

    [RelayCommand]
    private void Cancel() => onClose();
}
