using System.Collections.Concurrent;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Qound.Core.Audio;

/// <summary>
/// One output (Speaker or Virtual Mic) that stays open while the app runs. It owns a mixer, so playing a clip is only
/// "add it to the mixer": no device is opened per press. The bus volume applies at once, even to clips already playing,
/// and <see cref="SwapRenderer"/> switches output devices mid-clip without restarting playback.
/// </summary>
public sealed class OutputBus : IDisposable
{
    private readonly MixingSampleProvider mixer;
    private readonly VolumeSampleProvider master;
    private readonly DirectSumProvider sum;
    private readonly PeakTap peak;
    private readonly ConcurrentDictionary<ClipSource, byte> activeClipSources = new();
    private readonly object swapGate = new();
    private IAudioRenderer renderer;
    private ISampleProvider toDevice;
    private bool started;
    private bool disposed;

    public OutputBus(IAudioRenderer renderer)
    {
        this.renderer = renderer;
        DeviceRate = renderer.SampleRate;
        mixer = new MixingSampleProvider(AudioFormat.Engine)
        {
            // Keep producing silence when no clip is playing, so the device never stops.
            ReadFully = true,
        };
        mixer.MixerInputEnded += (sender, e) =>
        {
            if (e.SampleProvider is ClipSource source)
            {
                activeClipSources.TryRemove(source, out _);
                source.End();
            }
        };
        master = new VolumeSampleProvider(mixer);
        sum = new DirectSumProvider(master);
        peak = new PeakTap(sum);

        // One resampler per bus, only when the device does not run at the engine rate (for example 44.1 kHz).
        toDevice = BuildToDevice(DeviceRate);
        this.renderer.Invalidated += OnRendererInvalidated;
    }

    /// <summary>Raised when the active renderer is invalidated (device unplugged, sleep/resume, or format change).</summary>
    public event EventHandler? Invalidated;

    /// <summary>The rate this bus mixes at: always <see cref="AudioFormat.EngineRate"/>. Clips must arrive at it.</summary>
    public int SampleRate => AudioFormat.EngineRate;

    /// <summary>The rate the device runs at. The bus resamples to it when it differs from the engine rate.</summary>
    public int DeviceRate { get; private set; }

    /// <summary>The bus volume from 0 to 1 (Personal or Others in the Mixer).</summary>
    public float Volume
    {
        get => master.Volume;
        set => master.Volume = Math.Clamp(value, 0f, 1f);
    }

    /// <summary>Starts the device. Call once.</summary>
    public void Start()
    {
        lock (swapGate)
        {
            if (disposed || started)
            {
                return;
            }

            started = true;
            renderer.Start(toDevice);
        }
    }

    /// <summary>
    /// Swaps the underlying output device while keeping the mixer and all currently playing clips intact, so playback
    /// continues on the new device from the exact same point. Disposes the previous renderer.
    /// </summary>
    public void SwapRenderer(IAudioRenderer newRenderer)
    {
        IAudioRenderer oldRenderer;
        lock (swapGate)
        {
            if (disposed)
            {
                newRenderer.Dispose();
                return;
            }

            oldRenderer = renderer;
            oldRenderer.Invalidated -= OnRendererInvalidated;
            oldRenderer.Dispose();

            DeviceRate = newRenderer.SampleRate;
            toDevice = BuildToDevice(DeviceRate);
            renderer = newRenderer;
            renderer.Invalidated += OnRendererInvalidated;

            if (started)
            {
                renderer.Start(toDevice);
            }
        }
    }

    /// <summary>
    /// The largest sample sent to the device (after the bus volume) since the last call, 0 to 1 or more when clipping,
    /// then starts again from 0. For the meters' UI timer; never blocks the audio thread.
    /// </summary>
    public float TakePeakLevel() => peak.Take();

    /// <summary>
    /// Attaches (or clears) a direct input (such as Mic Voice) summed AFTER the clip <see cref="Volume"/> slider, so
    /// Personal/Others scale clips only (Q4).
    /// </summary>
    public void SetDirectInput(ISampleProvider? input) => sum.SetDirectInput(input);

    /// <summary>Adds a clip to the mix. It leaves the mix by itself when it returns no more samples.</summary>
    public void Add(ISampleProvider input)
    {
        if (input is ClipSource source)
        {
            activeClipSources[source] = 0;
        }

        mixer.AddMixerInput(input);
    }

    public void Dispose()
    {
        IAudioRenderer toDispose;
        lock (swapGate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            toDispose = renderer;
            toDispose.Invalidated -= OnRendererInvalidated;
        }

        toDispose.Dispose();
        mixer.RemoveAllMixerInputs();
        foreach (var source in activeClipSources.Keys.ToArray())
        {
            if (activeClipSources.TryRemove(source, out _))
            {
                source.End();
            }
        }
    }

    private ISampleProvider BuildToDevice(int deviceRate) =>
        deviceRate == AudioFormat.EngineRate ? peak : new WdlResamplingSampleProvider(peak, deviceRate);

    private void OnRendererInvalidated(object? sender, EventArgs e) => Invalidated?.Invoke(this, EventArgs.Empty);

    /// <summary>Sums the clip mix with an optional direct input (Mic Voice) using a reusable scratch buffer (zero alloc).</summary>
    private sealed class DirectSumProvider(ISampleProvider clips) : ISampleProvider
    {
        private ISampleProvider? direct;
        private float[] scratch = new float[4096];

        public WaveFormat WaveFormat => clips.WaveFormat;

        public void SetDirectInput(ISampleProvider? input) => Volatile.Write(ref direct, input);

        public int Read(Span<float> buffer)
        {
            var read = clips.Read(buffer);
            var extra = Volatile.Read(ref direct);
            if (extra is null || read <= 0)
            {
                return read;
            }

            if (scratch.Length < read)
            {
                scratch = new float[read];
            }

            var extraSpan = scratch.AsSpan(0, read);
            var got = extra.Read(extraSpan);
            for (var i = 0; i < got; i++)
            {
                buffer[i] += extraSpan[i];
            }

            return read;
        }
    }
}
