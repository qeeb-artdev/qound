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

    public OutputBus(IAudioRenderer renderer)
    {
        this.renderer = renderer;
        SampleRate = renderer.SampleRate;
        mixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, 2))
        {
            // Keep producing silence when no clip is playing, so the device never stops.
            ReadFully = true,
        };
        mixer.MixerInputEnded += (_, e) => (e.SampleProvider as ClipSource)?.End();
        master = new VolumeSampleProvider(mixer);
    }

    /// <summary>The sample rate of this output. Clips are converted to it before they are added.</summary>
    public int SampleRate { get; }

    /// <summary>The bus volume from 0 to 1 (Personal or Others in the Mixer).</summary>
    public float Volume
    {
        get => master.Volume;
        set => master.Volume = Math.Clamp(value, 0f, 1f);
    }

    /// <summary>Starts the device. Call once.</summary>
    public void Start() => renderer.Start(master);

    /// <summary>Adds a clip to the mix. It leaves the mix by itself when it returns no more samples.</summary>
    public void Add(ISampleProvider input) => mixer.AddMixerInput(input);

    public void Dispose() => renderer.Dispose();
}
