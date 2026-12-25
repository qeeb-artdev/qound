using Qound.Core.Presentation;
using Qound.Core.Settings;
using Qound.Core.Storage;

namespace Qound.Core.Voice;

/// <summary>
/// Handles CPU overload fallback from High quality noise cancellation (Q29, Q31): switches to Standard, saves it to
/// settings, and displays the exact spec message — or switches to NC Off with the Q29 message if Standard is down.
/// </summary>
public sealed class HighQualityFallback
{
    private readonly SettingsStore settings;
    private readonly MessageQueue messages;
    private readonly Func<bool> isStandardAvailable;
    private readonly Action<NoiseCancellation> applyEffectiveLevel;

    public HighQualityFallback(
        SettingsStore settings,
        MessageQueue messages,
        Func<bool> isStandardAvailable,
        Action<NoiseCancellation> applyEffectiveLevel)
    {
        this.settings = settings;
        this.messages = messages;
        this.isStandardAvailable = isStandardAvailable;
        this.applyEffectiveLevel = applyEffectiveLevel;
    }

    public NoiseCancellation Trigger()
    {
        if (isStandardAvailable())
        {
            applyEffectiveLevel(NoiseCancellation.Standard);
            SaveLevel(NoiseCancellation.Standard);
            messages.ShowInfo(NoiseMessages.HighQualityTooHeavy);
            return NoiseCancellation.Standard;
        }

        applyEffectiveLevel(NoiseCancellation.Off);
        SaveLevel(NoiseCancellation.Off);
        messages.ShowInfo(NoiseMessages.LevelDown(NoiseCancellation.HighQuality, NoiseCancellation.Off));
        return NoiseCancellation.Off;
    }

    private void SaveLevel(NoiseCancellation level)
    {
        try
        {
            settings.Update(s => s with { NoiseCancellation = level });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            messages.ShowError(StorageMessages.NotSaved);
        }
    }
}
