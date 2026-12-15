using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Qound.Core.Audio;

/// <summary>
/// One output (Speaker or Virtual Mic) that stays open while the app runs. It owns a mixer, so playing a clip is only
/// "add it to the mixer": no device is opened per press. The bus volume applies at once, even to clips already playing.
/// </summary>
public sealed class OutputBus : IDisposable
{
    private readonly IAudioRenderer renderer;
    private readonly MixingSampleProvider mixer;
    private readonly VolumeSampleProvider master;
    private readonly PeakTap peak;
    private readonly ISampleProvider toDevice;

    public OutputBus(IAudioRenderer renderer)
    {
        this.renderer = renderer;
        DeviceRate = renderer.SampleRate;
        mixer = new MixingSampleProvider(AudioFormat.Engine)
        {
            // Keep producing silence when no clip is playing, so the device never stops.
            ReadFully = true,
        };
        mixer.MixerInputEnded += (_, e) => (e.SampleProvider as ClipSource)?.End();
        master = new VolumeSampleProvider(mixer);
        peak = new PeakTap(master);

        // One resampler per bus, only when the device does not run at the engine rate (for example 44.1 kHz).
        toDevice = DeviceRate == AudioFormat.EngineRate ? peak : new WdlResamplingSampleProvider(peak, DeviceRate);
    }

    /// <summary>The rate this bus mixes at: always <see cref="AudioFormat.EngineRate"/>. Clips must arrive at it.</summary>
    public int SampleRate => AudioFormat.EngineRate;

    /// <summary>The rate the device runs at. The bus resamples to it when it differs from the engine rate.</summary>
    public int DeviceRate { get; }

    /// <summary>The bus volume from 0 to 1 (Personal or Others in the Mixer).</summary>
    public float Volume
    {
        get => master.Volume;
        set => master.Volume = Math.Clamp(value, 0f, 1f);
    }

    /// <summary>Starts the device. Call once.</summary>
    public void Start() => renderer.Start(toDevice);

    /// <summary>
    /// The largest sample sent to the device (after the bus volume) since the last call, 0 to 1 or more when clipping,
    /// then starts again from 0. For the meters' UI timer; never blocks the audio thread.
    /// </summary>
    public float TakePeakLevel() => peak.Take();

    /// <summary>Adds a clip to the mix. It leaves the mix by itself when it returns no more samples.</summary>
    public void Add(ISampleProvider input) => mixer.AddMixerInput(input);

    public void Dispose() => renderer.Dispose();
}
