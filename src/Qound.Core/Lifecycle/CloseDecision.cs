using Qound.Core.Settings;

namespace Qound.Core.Lifecycle;

public enum CloseRequestAction
{
    HideToTray,
    ShowCloseDialog,
    Exit,
}

public enum CloseDialogChoice
{
    GotIt,
    QuitInstead,
}

public sealed record CloseDialogOutcome(bool ShouldExit, QoundSettings UpdatedSettings);

/// <summary>
/// Pure close-to-tray rules (Q26, canvas frame 18):
/// - CloseToTray off -> Exit immediately.
/// - CloseToTray on and FirstCloseDialogShown false -> ShowCloseDialog on every close until "Don't show this again" is ticked.
/// - Got it + ticked -> Hide and set FirstCloseDialogShown = true.
/// - Quit instead + ticked -> Exit, set FirstCloseDialogShown = true and CloseToTray = false.
/// - Unticked -> changes nothing, so the dialog shows again next close.
/// </summary>
public static class CloseDecision
{
    public static CloseRequestAction OnCloseRequested(QoundSettings settings)
    {
        if (!settings.CloseToTray)
        {
            return CloseRequestAction.Exit;
        }

        return settings.FirstCloseDialogShown
            ? CloseRequestAction.HideToTray
            : CloseRequestAction.ShowCloseDialog;
    }

    public static CloseDialogOutcome OnCloseDialogChoice(
        QoundSettings current,
        CloseDialogChoice choice,
        bool dontShowAgain)
    {
        var shouldExit = choice == CloseDialogChoice.QuitInstead;
        if (!dontShowAgain)
        {
            return new CloseDialogOutcome(shouldExit, current);
        }

        var updated = shouldExit
            ? current with { FirstCloseDialogShown = true, CloseToTray = false }
            : current with { FirstCloseDialogShown = true };
        return new CloseDialogOutcome(shouldExit, updated);
    }
}
