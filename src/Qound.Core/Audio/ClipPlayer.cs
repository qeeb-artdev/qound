using System.Collections.Concurrent;
using Qound.Core.Settings;

namespace Qound.Core.Audio;

/// <summary>
/// Plays clips once, to the Speaker (Personal) and the Virtual Mic (Others) at the same time. Both outputs stay open
/// while the player runs, and each has its own mixer, so several clips can play together and a press is quick.
/// </summary>
public sealed class ClipPlayer : IDisposable
{
    private readonly IOutputFactory outputs;
    private readonly IClipLoader loader;
    private readonly ConcurrentDictionary<ClipPlayback, byte> active = new();
    private OutputBus? speaker;
    private OutputBus? virtualMic;
    private float personalVolume = 1f;
    private float othersVolume = 1f;
    private readonly object playGate = new();
    private bool started;

    public ClipPlayer(IOutputFactory outputs, IClipLoader loader)
    {
        this.outputs = outputs;
        this.loader = loader;
    }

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

    /// <summary>True when CABLE Input was found at <see cref="Start"/>.</summary>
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
            speakerBus.Start();
            if (virtualMicBus is not null)
            {
                virtualMicBus.Volume = othersVolume;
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
        var speakerBus = speaker ?? throw new InvalidOperationException("Call Start before Play.");
        var virtualBus = virtualMic;
        var volume = Math.Clamp(request.Volume, 0f, ClipRequest.MaxVolume);
        var buses = virtualBus is null ? new[] { speakerBus } : new[] { speakerBus, virtualBus };

        // One press at a time, so two quick presses can't both restart the clip.
        lock (playGate)
        {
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

    private static void DisposeAll(List<IClipStream> streams)
    {
        foreach (var stream in streams)
        {
            stream.Dispose();
        }
    }
}
