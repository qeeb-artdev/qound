using System.Collections.Concurrent;
using NAudio.Wave;
using Qound.Core.Devices;
using Qound.Core.Settings;

namespace Qound.Core.Audio;

/// <summary>
/// Plays clips once, to the Speaker (Personal) and the Virtual Mic (Others) at the same time. Both outputs stay open
/// while the player runs, and each has its own mixer, so several clips can play together and a press is quick.
/// Supports hot-swapping Speaker and Virtual Mic devices without restarting playing clips.
/// </summary>
public sealed class ClipPlayer : IDisposable
{
    private readonly IOutputFactory? outputs;
    private readonly IRendererFactory? rendererFactory;
    private readonly IClipLoader loader;
    private readonly ConcurrentDictionary<ClipPlayback, byte> active = new();
    private OutputBus? speaker;
    private OutputBus? virtualMic;
    private ISampleProvider? virtualMicDirectInput;
    private float personalVolume = 1f;
    private float othersVolume = 1f;
    private readonly object playGate = new();
    private bool started;

    public ClipPlayer(IOutputFactory outputs, IClipLoader loader)
    {
        this.outputs = outputs;
        this.loader = loader;
    }

    public ClipPlayer(IRendererFactory rendererFactory, IClipLoader loader)
    {
        this.rendererFactory = rendererFactory;
        this.loader = loader;
    }

    /// <summary>Raised when the Speaker renderer is invalidated (unplugged, sleep/resume, format change).</summary>
    public event EventHandler? SpeakerInvalidated;

    /// <summary>Raised when the Virtual Mic renderer is invalidated.</summary>
    public event EventHandler? VirtualMicInvalidated;

    /// <summary>Personal volume (what you hear), 0 to 1. Applies at once, even mid-clip.</summary>
    public float PersonalVolume
    {
        get => personalVolume;
        set
        {
            personalVolume = Math.Clamp(value, 0f, 1f);
            if (speaker is not null)
            {
                speaker.Volume = personalVolume;
            }
        }
    }

    /// <summary>Others volume (what listeners hear), 0 to 1. Applies at once, even mid-clip.</summary>
    public float OthersVolume
    {
        get => othersVolume;
        set
        {
            othersVolume = Math.Clamp(value, 0f, 1f);
            if (virtualMic is not null)
            {
                virtualMic.Volume = othersVolume;
            }
        }
    }

    /// <summary>True when a Speaker output is currently open.</summary>
    public bool HasSpeaker => speaker is not null;

    /// <summary>True when a Virtual Mic output (e.g. CABLE Input) is currently open.</summary>
    public bool VirtualMicAvailable => virtualMic is not null;

    /// <summary>How many clips are playing right now.</summary>
    public int ActiveCount => active.Count;

    /// <summary>Opens both outputs and keeps them open. Call once, at app start. Throws if there is no speaker.</summary>
    public void Start()
    {
        if (started)
        {
            return;
        }

        if (outputs is null)
        {
            throw new InvalidOperationException("Use Start(speakerDevice, virtualMicDevice) with IRendererFactory.");
        }

        var speakerBus = new OutputBus(outputs.OpenSpeaker());
        OutputBus? virtualMicBus = null;
        try
        {
            var virtualRenderer = outputs.OpenVirtualMic();
            if (virtualRenderer is not null)
            {
                virtualMicBus = new OutputBus(virtualRenderer);
            }

            speakerBus.Volume = personalVolume;
            speakerBus.Invalidated += OnSpeakerInvalidated;
            speakerBus.Start();
            if (virtualMicBus is not null)
            {
                virtualMicBus.Volume = othersVolume;
                virtualMicBus.SetDirectInput(virtualMicDirectInput);
                virtualMicBus.Invalidated += OnVirtualMicInvalidated;
                virtualMicBus.Start();
            }
        }
        catch
        {
            virtualMicBus?.Dispose();
            speakerBus.Dispose();
            throw;
        }

        speaker = speakerBus;
        virtualMic = virtualMicBus;
        started = true;
    }

    /// <summary>
    /// Starts the player with explicit devices (either may be null, Q37: Qound opens even with no output device).
    /// </summary>
    public void Start(AudioDevice? speakerDevice, AudioDevice? virtualMicDevice)
    {
        lock (playGate)
        {
            if (started)
            {
                return;
            }

            started = true;
        }

        UseSpeaker(speakerDevice);
        UseVirtualMic(virtualMicDevice);
    }

    /// <summary>Opens, swaps (mid-clip), or closes the Speaker output.</summary>
    public void UseSpeaker(AudioDevice? device)
    {
        if (rendererFactory is null)
        {
            throw new InvalidOperationException("UseSpeaker requires IRendererFactory.");
        }

        lock (playGate)
        {
            if (device is null)
            {
                if (speaker is not null)
                {
                    speaker.Invalidated -= OnSpeakerInvalidated;
                    speaker.Dispose();
                    speaker = null;
                }

                return;
            }

            var renderer = rendererFactory.Open(device);
            if (speaker is not null)
            {
                speaker.SwapRenderer(renderer);
            }
            else
            {
                var bus = new OutputBus(renderer) { Volume = personalVolume };
                bus.Invalidated += OnSpeakerInvalidated;
                bus.Start();
                speaker = bus;
            }
        }
    }

    /// <summary>Opens, swaps (mid-clip), or closes the Virtual Mic output. Safe to call while clips are playing.</summary>
    public void UseVirtualMic(AudioDevice? device)
    {
        if (rendererFactory is null)
        {
            throw new InvalidOperationException("UseVirtualMic requires IRendererFactory.");
        }

        lock (playGate)
        {
            if (device is null)
            {
                if (virtualMic is not null)
                {
                    virtualMic.Invalidated -= OnVirtualMicInvalidated;
                    virtualMic.Dispose();
                    virtualMic = null;
                }

                return;
            }

            var renderer = rendererFactory.Open(device);
            if (virtualMic is not null)
            {
                virtualMic.SwapRenderer(renderer);
            }
            else
            {
                var bus = new OutputBus(renderer) { Volume = othersVolume };
                bus.SetDirectInput(virtualMicDirectInput);
                bus.Invalidated += OnVirtualMicInvalidated;
                bus.Start();
                virtualMic = bus;
            }
        }
    }

    /// <summary>
    /// Attaches a direct input (Mic Voice) to the Virtual Mic bus only — never the Speaker — bypassing Others clip
    /// volume (Q4). Preserved if the Virtual Mic is added or swapped later.
    /// </summary>
    public void SetVirtualMicDirectInput(ISampleProvider? input)
    {
        lock (playGate)
        {
            virtualMicDirectInput = input;
            virtualMic?.SetDirectInput(input);
        }
    }

    /// <summary>
    /// What a press does when that clip is already playing (Settings > Audio). Restart by default. Set by the app from
    /// settings; applies to the next press.
    /// </summary>
    public PlayingClipRule PlayingClipRule { get; set; } = PlayingClipRule.Restart;

    /// <summary>
    /// Plays the clip once to every open output, and returns at once. A missing or damaged file does not throw: the
    /// outcome carries the message to show.
    /// <para>
    /// A library clip (non-empty ClipId) first stops every other library clip that is playing, so clips never stack
    /// (owner decision, 2026-12-15). Sounds without a ClipId, such as the test chime, are left alone and never stop
    /// anything. When the same clip is already playing, <see cref="PlayingClipRule"/> decides: Restart stops every copy
    /// of it before the new one starts, Stop stops them and starts nothing, Overlap plays another copy on top.
    /// </para>
    /// <para>
    /// Every copy that is stopped is marked stopped on both outputs before the new clip joins either mixer, and a file
    /// that is missing or can't be decoded stops nothing.
    /// </para>
    /// </summary>
    public PlayOutcome Play(ClipRequest request)
    {
        if (!started)
        {
            throw new InvalidOperationException("Call Start before Play.");
        }

        // One press at a time, so two quick presses can't both restart the clip.
        lock (playGate)
        {
            var speakerBus = speaker;
            if (speakerBus is null)
            {
                return new PlayOutcome(null, PlayError.NoSpeaker, AudioMessages.NoSpeaker, virtualMic is null);
            }

            var virtualBus = virtualMic;
            var volume = Math.Clamp(request.Volume, 0f, ClipRequest.MaxVolume);
            var buses = virtualBus is null ? new[] { speakerBus } : new[] { speakerBus, virtualBus };
            var playing = PlayingCopiesOf(request.ClipId);
            if (playing.Count > 0 && PlayingClipRule == PlayingClipRule.Stop)
            {
                StopEach(playing);
                return new PlayOutcome(null, PlayError.None, null, virtualBus is null) { StoppedPlaying = true };
            }

            // Open every stream first, so a bad file starts nothing on any output and stops nothing either.
            var streams = new List<IClipStream>(buses.Length);
            try
            {
                foreach (var bus in buses)
                {
                    var stream = loader.Open(request.Path, AudioFormat.EngineRate);
                    streams.Add(stream);
                    if (stream.WaveFormat.Channels != AudioFormat.Channels || stream.WaveFormat.SampleRate != bus.SampleRate)
                    {
                        throw new InvalidDataException("The clip was not converted to the engine format.");
                    }
                }
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                DisposeAll(streams);
                return new PlayOutcome(null, PlayError.FileMissing, ClipMessages.FileMissing, false);
            }
            catch (Exception)
            {
                DisposeAll(streams);
                return new PlayOutcome(null, PlayError.CannotDecode, ClipMessages.CannotDecode(request.Name), false);
            }

            // Other clips, and for Restart the old copies of this one, are marked stopped on both outputs before the new
            // one joins either mixer. A mixer adds an input only between buffers, and a stopped source gives nothing in
            // the next one, so two clips are never heard together on the Speaker or on CABLE Input.
            StopEach(PlayingOtherClips(request.ClipId));
            if (PlayingClipRule == PlayingClipRule.Restart)
            {
                StopEach(playing);
            }

            var playback = new ClipPlayback(request.ClipId, request.Name, volume, buses.Length, streams[0].Duration);
            active[playback] = 0;
            playback.Finished += (_, _) => active.TryRemove(playback, out _);

            var sources = new List<ClipSource>(buses.Length);
            for (var i = 0; i < buses.Length; i++)
            {
                sources.Add(playback.CreateSource(streams[i]));
            }

            for (var i = 0; i < buses.Length; i++)
            {
                buses[i].Add(sources[i]);
            }

            return new PlayOutcome(playback, PlayError.None, null, virtualBus is null);
        }
    }

    /// <summary>
    /// Plays an in-memory generated stream (such as the 2-second <see cref="TestChime"/>) once to every open output,
    /// without stopping any library clips.
    /// </summary>
    public PlayOutcome PlayGenerated(Func<IClipStream> streamFactory, string name, bool speakerOnly = false)
    {
        if (!started)
        {
            throw new InvalidOperationException("Call Start before Play.");
        }

        lock (playGate)
        {
            var speakerBus = speaker;
            if (speakerBus is null)
            {
                return new PlayOutcome(null, PlayError.NoSpeaker, AudioMessages.NoSpeaker, virtualMic is null);
            }

            var virtualBus = speakerOnly ? null : virtualMic;
            var buses = virtualBus is null ? new[] { speakerBus } : new[] { speakerBus, virtualBus };
            var streams = new List<IClipStream>(buses.Length);
            try
            {
                foreach (var _ in buses)
                {
                    streams.Add(streamFactory());
                }
            }
            catch
            {
                DisposeAll(streams);
                throw;
            }

            var playback = new ClipPlayback(Guid.Empty, name, 1f, buses.Length, streams[0].Duration);
            active[playback] = 0;
            playback.Finished += (_, _) => active.TryRemove(playback, out _);

            for (var i = 0; i < buses.Length; i++)
            {
                buses[i].Add(playback.CreateSource(streams[i]));
            }

            return new PlayOutcome(playback, PlayError.None, null, virtualMic is null);
        }
    }

    /// <summary>The largest Speaker sample since the last call (0 when there is no Speaker), then starts again from 0.</summary>
    public float TakeSpeakerPeak() => speaker?.TakePeakLevel() ?? 0f;

    /// <summary>The largest Virtual Mic sample since the last call (0 when there is none), then starts again from 0.</summary>
    public float TakeVirtualMicPeak() => virtualMic?.TakePeakLevel() ?? 0f;

    /// <summary>Stops every playing copy of <paramref name="clipId"/>.</summary>
    public void StopClip(Guid clipId)
    {
        if (clipId == Guid.Empty)
        {
            return;
        }

        foreach (var playback in active.Keys)
        {
            if (playback.ClipId == clipId)
            {
                playback.Stop();
            }
        }
    }

    /// <summary>Stops every clip that is playing.</summary>
    public void StopAll()
    {
        foreach (var playback in active.Keys)
        {
            playback.Stop();
        }
    }

    public void Dispose()
    {
        StopAll();
        speaker?.Dispose();
        virtualMic?.Dispose();
        speaker = null;
        virtualMic = null;
        started = false;
    }

    private List<ClipPlayback> PlayingCopiesOf(Guid clipId) =>
        clipId == Guid.Empty
            ? []
            : active.Keys.Where(p => p.ClipId == clipId && !p.IsStopped && !p.IsFinished).ToList();

    /// <summary>Library clips other than <paramref name="clipId"/> that are playing. None for a sound without an id.</summary>
    private List<ClipPlayback> PlayingOtherClips(Guid clipId) =>
        clipId == Guid.Empty
            ? []
            : active.Keys.Where(p => p.ClipId != Guid.Empty && p.ClipId != clipId && !p.IsStopped && !p.IsFinished).ToList();

    private static void StopEach(List<ClipPlayback> playbacks)
    {
        foreach (var playback in playbacks)
        {
            playback.Stop();
        }
    }

    private void OnSpeakerInvalidated(object? sender, EventArgs e) => SpeakerInvalidated?.Invoke(this, EventArgs.Empty);

    private void OnVirtualMicInvalidated(object? sender, EventArgs e) => VirtualMicInvalidated?.Invoke(this, EventArgs.Empty);

    private static void DisposeAll(List<IClipStream> streams)
    {
        foreach (var stream in streams)
        {
            stream.Dispose();
        }
    }
}
