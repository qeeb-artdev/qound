using Microsoft.Extensions.Time.Testing;
using Qound.Core.Presentation;

namespace Qound.Tests.Presentation;

public sealed class MessageQueueTests : IDisposable
{
    private readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero));
    private readonly MessageQueue queue;
    private int changes;

    public MessageQueueTests()
    {
        queue = new MessageQueue(time);
        queue.Changed += (_, _) => changes++;
    }

    public void Dispose() => queue.Dispose();

    [Fact]
    public void Starts_with_no_message()
    {
        Assert.Null(queue.Current);
    }

    [Fact]
    public void New_message_replaces_the_old_one()
    {
        queue.ShowError("Changes not saved. Check your storage remaining.");

        var newer = queue.ShowInfo("6 sounds added");

        Assert.Same(newer, queue.Current);
        Assert.Equal("6 sounds added", queue.Current!.Text);
        Assert.Equal(MessageKind.Info, queue.Current.Kind);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void Info_message_hides_after_6_seconds()
    {
        queue.ShowInfo("6 sounds added");

        time.Advance(TimeSpan.FromMilliseconds(5999));
        Assert.NotNull(queue.Current);

        time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Null(queue.Current);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void Error_stays_until_dismissed()
    {
        var error = queue.ShowError("Settings were reset because the file was damaged.");

        time.Advance(TimeSpan.FromHours(1));

        Assert.Same(error, queue.Current);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void Dismiss_hides_the_message_and_raises_changed()
    {
        queue.ShowError("Settings were reset because the file was damaged.");

        queue.Dismiss();

        Assert.Null(queue.Current);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void Dismiss_with_nothing_on_show_does_nothing()
    {
        queue.Dismiss();

        Assert.Equal(0, changes);
    }

    [Fact]
    public void Closing_an_old_message_never_hides_a_newer_one()
    {
        var older = queue.ShowError("Old");
        var newer = queue.ShowError("New");

        Assert.False(queue.Dismiss(older.Id));

        Assert.Same(newer, queue.Current);
    }

    [Fact]
    public void A_replaced_info_message_does_not_hide_the_newer_one_early()
    {
        queue.ShowInfo("First");
        time.Advance(TimeSpan.FromSeconds(3));
        queue.ShowInfo("Second");

        time.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal("Second", queue.Current?.Text);

        time.Advance(TimeSpan.FromSeconds(3));
        Assert.Null(queue.Current);
    }

    [Fact]
    public void An_error_that_replaces_info_is_not_hidden_by_the_info_timer()
    {
        queue.ShowInfo("6 sounds added");
        queue.ShowError("Not enough space to copy Airhorn.mp3.");

        time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(MessageKind.Error, queue.Current?.Kind);
    }

    [Fact]
    public void The_same_text_shown_twice_is_two_messages_and_restarts_the_timer()
    {
        var first = queue.ShowInfo("Saved");
        time.Advance(TimeSpan.FromSeconds(4));
        var second = queue.ShowInfo("Saved");

        time.Advance(TimeSpan.FromSeconds(4));

        Assert.NotEqual(first.Id, second.Id);
        Assert.Same(second, queue.Current);
    }
}
