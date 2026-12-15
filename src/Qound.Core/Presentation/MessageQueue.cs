namespace Qound.Core.Presentation;

/// <summary>Information hides by itself; an error stays until the user closes it.</summary>
public enum MessageKind
{
    Info,
    Error,
}

/// <summary>One message for the bar at the top of the page. <see cref="Id"/> tells two showings of the same text apart.</summary>
public sealed record AppMessage(long Id, string Text, MessageKind Kind);

/// <summary>
/// The message bar's state: one message at a time, and the newest replaces the old one. Information hides after
/// 6 seconds; an error stays until it is dismissed. <see cref="Changed"/> may be raised on a timer thread.
/// </summary>
public sealed class MessageQueue : IDisposable
{
    /// <summary>How long information stays before it hides.</summary>
    public static readonly TimeSpan InfoDuration = TimeSpan.FromSeconds(6);

    private readonly TimeProvider time;
    private readonly object gate = new();
    private AppMessage? current;
    private ITimer? hideTimer;
    private long nextId;

    public MessageQueue(TimeProvider time) => this.time = time;

    /// <summary>Raised after <see cref="Current"/> changes, on the thread that changed it (a timer thread for a hide).</summary>
    public event EventHandler? Changed;

    /// <summary>The message on show, or null when the bar is hidden.</summary>
    public AppMessage? Current
    {
        get
        {
            lock (gate)
            {
                return current;
            }
        }
    }

    public AppMessage ShowInfo(string text) => Show(text, MessageKind.Info);

    public AppMessage ShowError(string text) => Show(text, MessageKind.Error);

    /// <summary>Shows <paramref name="text"/> in place of any message on show.</summary>
    public AppMessage Show(string text, MessageKind kind)
    {
        ArgumentNullException.ThrowIfNull(text);
        AppMessage message;
        lock (gate)
        {
            hideTimer?.Dispose();
            hideTimer = null;
            message = new AppMessage(++nextId, text, kind);
            current = message;
            if (kind == MessageKind.Info)
            {
                hideTimer = time.CreateTimer(_ => Dismiss(message.Id), null, InfoDuration, Timeout.InfiniteTimeSpan);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return message;
    }

    /// <summary>Hides the message on show, if any.</summary>
    public void Dismiss()
    {
        AppMessage? shown = Current;
        if (shown is not null)
        {
            Dismiss(shown.Id);
        }
    }

    /// <summary>Hides the message with this id if it is still on show, so closing an old message never hides a newer one.</summary>
    public bool Dismiss(long id)
    {
        lock (gate)
        {
            if (current?.Id != id)
            {
                return false;
            }

            current = null;
            hideTimer?.Dispose();
            hideTimer = null;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Dispose()
    {
        lock (gate)
        {
            hideTimer?.Dispose();
            hideTimer = null;
        }
    }
}
