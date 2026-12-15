using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Qound.App.Services;
using Qound.Core.Presentation;

namespace Qound.App.Shell;

/// <summary>
/// The bar at the top of the page. All the rules (one at a time, info hides after 6 s, errors stay) live in
/// <see cref="MessageQueue"/>; this only mirrors its current message on the UI thread.
/// </summary>
public sealed partial class MessageBarViewModel : ObservableObject
{
    private readonly MessageQueue queue;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVisible), nameof(IsError), nameof(Text))]
    private AppMessage? message;

    public MessageBarViewModel(MessageQueue queue, UiDispatcher ui)
    {
        this.queue = queue;
        message = queue.Current;
        queue.Changed += (_, _) => ui.Post(() => Message = queue.Current);
    }

    public bool IsVisible => Message is not null;

    public bool IsError => Message?.Kind == MessageKind.Error;

    public string Text => Message?.Text ?? "";

    [RelayCommand]
    private void Dismiss()
    {
        if (Message is { } shown)
        {
            queue.Dismiss(shown.Id);
        }
    }
}
