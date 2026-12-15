using System.Collections.Concurrent;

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
    /// Plays the clip once to every open output, and returns at once. A missing or damaged file does not throw: the
    /// outcome carries the message to show.
    /// </summary>
    public PlayOutcome Play(ClipRequest request)
    {
        var speakerBus = speaker ?? throw new InvalidOperationException("Call Start before Play.");
        var virtualBus = virtualMic;
        var volume = Math.Clamp(request.Volume, 0f, ClipRequest.MaxVolume);

        // Open every stream first, so a bad file starts nothing on any output.
        var buses = virtualBus is null ? new[] { speakerBus } : new[] { speakerBus, virtualBus };
        var streams = new List<IClipStream>(buses.Length);
        try
        {
            foreach (var bus in buses)
            {
                var stream = loader.Open(request.Path, bus.SampleRate);
                streams.Add(stream);
                if (stream.WaveFormat.Channels != 2 || stream.WaveFormat.SampleRate != bus.SampleRate)
                {
                    throw new InvalidDataException("The clip was not converted to the output format.");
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

        var playback = new ClipPlayback(request.Name, volume, buses.Length);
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

    private static void DisposeAll(List<IClipStream> streams)
    {
        foreach (var stream in streams)
        {
            stream.Dispose();
        }
    }
}
