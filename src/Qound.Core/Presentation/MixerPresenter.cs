using Qound.Core.Audio;
using Qound.Core.Meters;
using Qound.Core.Settings;
using Qound.Core.Storage;

namespace Qound.Core.Presentation;

public readonly record struct MixerMetersSnapshot(
    MeterReading Personal,
    MeterReading Others,
    MeterReading Mic);

/// <summary>
/// Plain C# state for the Mixer page (frames 15 and 17): Personal, Others, Mic Voice, Volume, Noise cancellation,
/// debounced slider saves (Q25), unavailable noise levels (Q29/Q30), and the 2-second Test chime + striped meters.
/// </summary>
public sealed class MixerPresenter : IDisposable
{
    private readonly SettingsStore settings;
    private readonly MessageQueue messages;
    private readonly Func<PlayOutcome>? playTestChime;
    private readonly Func<float> takePersonalPeak;
    private readonly Func<float> takeOthersPeak;
    private readonly Func<float> takeMicPeak;
    private readonly MeterModel personalMeter;
    private readonly MeterModel othersMeter;
    private readonly MeterModel micMeter;
    private readonly object gate = new();
    private ClipPlayback? activeTest;
    private HashSet<NoiseCancellation> unavailableNoiseLevels = [];
    private bool micAccessUnavailable;

    public MixerPresenter(
        SettingsStore settings,
        MessageQueue messages,
        TimeProvider time,
        Func<PlayOutcome>? playTestChime = null,
        Func<float>? takePersonalPeak = null,
        Func<float>? takeOthersPeak = null,
        Func<float>? takeMicPeak = null)
    {
        this.settings = settings;
        this.messages = messages;
        this.playTestChime = playTestChime;
        this.takePersonalPeak = takePersonalPeak ?? (() => 0f);
        this.takeOthersPeak = takeOthersPeak ?? (() => 0f);
        this.takeMicPeak = takeMicPeak ?? (() => 0f);
        personalMeter = new MeterModel(time);
        othersMeter = new MeterModel(time);
        micMeter = new MeterModel(time);
        settings.Changed += OnSettingsChanged;
        settings.DeferredSaveFailed += OnDeferredSaveFailed;
    }

    /// <summary>Raised when settings, unavailable noise levels, mic availability, or test state change.</summary>
    public event EventHandler? Changed;

    public int PersonalVolume => settings.Current.PersonalVolume;

    public int OthersVolume => settings.Current.OthersVolume;

    public bool MicVoiceOn => !micAccessUnavailable && settings.Current.MicVoiceOn;

    public int MicVoiceVolume => settings.Current.MicVoiceVolume;

    public NoiseCancellation NoiseCancellation => settings.Current.NoiseCancellation;

    public bool MicAccessUnavailable => micAccessUnavailable;

    public bool IsTesting
    {
        get
        {
            lock (gate)
            {
                return activeTest is { IsFinished: false, IsStopped: false };
            }
        }
    }

    public bool IsNoiseLevelAvailable(NoiseCancellation level)
    {
        lock (gate)
        {
            return !unavailableNoiseLevels.Contains(level);
        }
    }

    public void SetUnavailableNoiseLevels(IEnumerable<NoiseCancellation> levels)
    {
        lock (gate)
        {
            var next = levels.ToHashSet();
            if (unavailableNoiseLevels.SetEquals(next))
            {
                return;
            }

            unavailableNoiseLevels = next;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetMicAccessUnavailable(bool unavailable)
    {
        if (micAccessUnavailable == unavailable)
        {
            return;
        }

        micAccessUnavailable = unavailable;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetPersonalVolume(int percent) =>
        settings.UpdateDeferred(s => s with { PersonalVolume = percent });

    public void SetOthersVolume(int percent) =>
        settings.UpdateDeferred(s => s with { OthersVolume = percent });

    public void SetMicVoiceVolume(int percent) =>
        settings.UpdateDeferred(s => s with { MicVoiceVolume = percent });

    public void SetMicVoiceOn(bool on)
    {
        if (micAccessUnavailable && on)
        {
            return;
        }

        SaveImmediate(s => s with { MicVoiceOn = on });
    }

    public void SetNoiseCancellation(NoiseCancellation level)
    {
        if (!IsNoiseLevelAvailable(level))
        {
            return;
        }

        SaveImmediate(s => s with { NoiseCancellation = level });
    }

    /// <summary>Starts or stops the 2-second test chime and its striped meters (frame 17).</summary>
    public void ToggleTest()
    {
        if (IsTesting)
        {
            StopTest();
        }
        else
        {
            StartTest();
        }
    }

    public void StartTest()
    {
        if (playTestChime is null)
        {
            messages.ShowError(AudioMessages.NoSpeaker);
            return;
        }

        StopTest();
        personalMeter.Reset();
        othersMeter.Reset();
        micMeter.Reset();

        // Drain stale peaks accumulated before Test started.
        _ = takePersonalPeak();
        _ = takeOthersPeak();
        _ = takeMicPeak();

        var outcome = playTestChime();
        if (!outcome.Started)
        {
            if (outcome.Message is { } msg)
            {
                messages.ShowError(msg);
            }

            return;
        }

        var playback = outcome.Playback!;
        lock (gate)
        {
            activeTest = playback;
        }

        playback.Finished += OnTestFinished;
        if (playback.IsFinished)
        {
            OnTestFinished(playback, EventArgs.Empty);
            return;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void StopTest()
    {
        ClipPlayback? current;
        lock (gate)
        {
            current = activeTest;
            activeTest = null;
        }

        if (current is not null)
        {
            current.Finished -= OnTestFinished;
            current.Stop();
            personalMeter.Reset();
            othersMeter.Reset();
            micMeter.Reset();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Polled at ~30 Hz by the UI timer while <see cref="IsTesting"/> is true.</summary>
    public MixerMetersSnapshot SampleMeters()
    {
        if (!IsTesting)
        {
            return new MixerMetersSnapshot(MeterReading.Silent, MeterReading.Silent, MeterReading.Silent);
        }

        var personal = personalMeter.Update(takePersonalPeak());
        var others = othersMeter.Update(takeOthersPeak());
        var mic = micAccessUnavailable ? MeterReading.Silent : micMeter.Update(takeMicPeak());
        return new MixerMetersSnapshot(personal, others, mic);
    }

    public void Dispose()
    {
        StopTest();
        settings.Changed -= OnSettingsChanged;
        settings.DeferredSaveFailed -= OnDeferredSaveFailed;
    }

    private void SaveImmediate(Func<QoundSettings, QoundSettings> change)
    {
        try
        {
            settings.Update(change);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            messages.ShowError(StorageMessages.NotSaved);
        }
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e) =>
        Changed?.Invoke(this, EventArgs.Empty);

    private void OnDeferredSaveFailed(object? sender, Exception e) =>
        messages.ShowError(StorageMessages.NotSaved);

    private void OnTestFinished(object? sender, EventArgs e)
    {
        if (sender is not ClipPlayback playback)
        {
            return;
        }

        playback.Finished -= OnTestFinished;
        var cleared = false;
        lock (gate)
        {
            if (ReferenceEquals(activeTest, playback))
            {
                activeTest = null;
                cleared = true;
            }
        }

        if (cleared)
        {
            personalMeter.Reset();
            othersMeter.Reset();
            micMeter.Reset();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
