using Qound.Core.Lifecycle;

namespace Qound.Tests.Lifecycle;

public sealed class StartupArgsTests
{
    [Fact]
    public void Background_flag_starts_hidden_and_no_flag_shows_window()
    {
        Assert.True(StartupArgs.Parse(["--background"]).StartHidden);
        Assert.True(StartupArgs.Parse(["--BACKGROUND"]).StartHidden);
        Assert.False(StartupArgs.Parse([]).StartHidden);
        Assert.False(StartupArgs.Parse(null).StartHidden);
    }
}
