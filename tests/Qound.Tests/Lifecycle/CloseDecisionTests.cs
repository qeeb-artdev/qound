using Qound.Core.Lifecycle;
using Qound.Core.Settings;

namespace Qound.Tests.Lifecycle;

public sealed class CloseDecisionTests
{
    [Fact]
    public void Close_to_tray_off_exits()
    {
        var settings = new QoundSettings { CloseToTray = false, FirstCloseDialogShown = false };
        Assert.Equal(CloseRequestAction.Exit, CloseDecision.OnCloseRequested(settings));
    }

    [Fact]
    public void Close_shows_dialog_until_dont_show_again_is_ticked()
    {
        var initial = new QoundSettings { CloseToTray = true, FirstCloseDialogShown = false };
        Assert.Equal(CloseRequestAction.ShowCloseDialog, CloseDecision.OnCloseRequested(initial));

        // Got it unticked -> hides, does not suppress dialog next time
        var untickedGotIt = CloseDecision.OnCloseDialogChoice(initial, CloseDialogChoice.GotIt, dontShowAgain: false);
        Assert.False(untickedGotIt.ShouldExit);
        Assert.False(untickedGotIt.UpdatedSettings.FirstCloseDialogShown);
        Assert.Equal(CloseRequestAction.ShowCloseDialog, CloseDecision.OnCloseRequested(untickedGotIt.UpdatedSettings));

        // Got it ticked -> hides and never asks again
        var tickedGotIt = CloseDecision.OnCloseDialogChoice(initial, CloseDialogChoice.GotIt, dontShowAgain: true);
        Assert.False(tickedGotIt.ShouldExit);
        Assert.True(tickedGotIt.UpdatedSettings.FirstCloseDialogShown);
        Assert.True(tickedGotIt.UpdatedSettings.CloseToTray);
        Assert.Equal(CloseRequestAction.HideToTray, CloseDecision.OnCloseRequested(tickedGotIt.UpdatedSettings));
    }

    [Fact]
    public void Quit_instead_unticked_asks_again_and_ticked_turns_close_to_tray_off()
    {
        var initial = new QoundSettings { CloseToTray = true, FirstCloseDialogShown = false };

        var untickedQuit = CloseDecision.OnCloseDialogChoice(initial, CloseDialogChoice.QuitInstead, dontShowAgain: false);
        Assert.True(untickedQuit.ShouldExit);
        Assert.True(untickedQuit.UpdatedSettings.CloseToTray);
        Assert.False(untickedQuit.UpdatedSettings.FirstCloseDialogShown);

        var tickedQuit = CloseDecision.OnCloseDialogChoice(initial, CloseDialogChoice.QuitInstead, dontShowAgain: true);
        Assert.True(tickedQuit.ShouldExit);
        Assert.False(tickedQuit.UpdatedSettings.CloseToTray);
        Assert.True(tickedQuit.UpdatedSettings.FirstCloseDialogShown);
        Assert.Equal(CloseRequestAction.Exit, CloseDecision.OnCloseRequested(tickedQuit.UpdatedSettings));
    }
}
