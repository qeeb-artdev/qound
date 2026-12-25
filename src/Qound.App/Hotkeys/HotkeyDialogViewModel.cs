using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Qound.Core.Hotkeys;

namespace Qound.App.Hotkeys;

/// <summary>View model for the Set hotkey dialog (frame 12), wrapping <see cref="HotkeyDialogModel"/>.</summary>
public sealed partial class HotkeyDialogViewModel : ObservableObject
{
    private readonly HotkeyDialogModel model;
    private readonly Action<KeyChord?> onSave;
    private readonly Action onClose;

    public HotkeyDialogViewModel(
        string targetName,
        HotkeyDialogModel model,
        Action<KeyChord?> onSave,
        Action onClose)
    {
        TargetName = targetName;
        this.model = model;
        this.onSave = onSave;
        this.onClose = onClose;
    }

    public string Title => "Set hotkey";

    public string TargetName { get; }

    public string DisplayText => model.DisplayText;

    public bool IsEmpty => model.Chord is null;

    public string? ErrorMessage => model.ErrorMessage;

    public bool HasError => model.HasError;

    public bool CanSave => model.CanSave;

    public void HandleKey(HotkeyModifiers modifiers, HotkeyKey key)
    {
        if (key == HotkeyKey.Escape)
        {
            Cancel();
            return;
        }

        if (key == HotkeyKey.Backspace)
        {
            model.Clear();
            NotifyModelChanged();
            return;
        }

        if (model.Press(modifiers, key))
        {
            NotifyModelChanged();
        }
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        var chord = model.Chord;
        onSave(chord);
        onClose();
    }

    [RelayCommand]
    private void Cancel()
    {
        model.Cancel();
        onClose();
    }

    private void NotifyModelChanged()
    {
        OnPropertyChanged(nameof(DisplayText));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(ErrorMessage));
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(CanSave));
        SaveCommand.NotifyCanExecuteChanged();
    }
}
