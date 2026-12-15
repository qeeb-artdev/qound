using NAudio.Wave;
using Qound.Core.Audio;
using Xunit.Abstractions;

namespace Qound.Tests.Audio;

/// <summary>
/// Runs only when the environment variable QOUND_AUDIO_TEST is 1, on Windows. Skipped otherwise, so CI and normal
/// <c>dotnet test</c> runs never touch real audio devices.
/// </summary>
public sealed class AudioDeviceFactAttribute : FactAttribute
{
    public const string Variable = "QOUND_AUDIO_TEST";

    public AudioDeviceFactAttribute()
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable(Variable) != "1")
        {
            Skip = $"Plays real audio. Set {Variable}=1 on Windows to run it.";
        }
    }
}

public class DevicePlaybackTests
{
    private readonly ITestOutputHelper output;

    public DevicePlaybackTests(ITestOutputHelper output) => this.output = output;

    [AudioDeviceFact]
    public void Plays_a_two_second_tone_once_to_speaker_and_cable_input()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var player = new ClipPlayer(new WasapiOutputFactory(), new ToneLoader());
        player.Start();
        output.WriteLine(player.VirtualMicAvailable
            ? "CABLE Input found: the tone also goes to the virtual mic (hear it on CABLE Output)."
            : "CABLE Input not found: the tone plays on the speaker only.");

        using var finished = new ManualResetEventSlim();
        var outcome = player.Play(new ClipRequest("tone", "Test tone"));
        Assert.True(outcome.Started, outcome.Message);
        outcome.Playback!.Finished += (_, _) => finished.Set();
        if (outcome.Playback.IsFinished)
        {
            finished.Set();
        }

        Assert.True(finished.Wait(TimeSpan.FromSeconds(5)), "The tone did not finish within 5 seconds.");
        Assert.Equal(0, player.ActiveCount);
    }

    /// <summary>Makes a 2-second 440 Hz tone in code, so no sound file is needed.</summary>
    private sealed class ToneLoader : IClipLoader
    {
        public IClipStream Open(string path, int sampleRate) => new Tone(sampleRate, seconds: 2);
    }

    private sealed class Tone : IClipStream
    {
        private const float Level = 0.2f;
        private const double Frequency = 440;
        private readonly int sampleRate;
        private readonly int totalFrames;
        private readonly int fadeFrames;
        private int frame;

        public Tone(int sampleRate, int seconds)
        {
            this.sampleRate = sampleRate;
            totalFrames = sampleRate * seconds;
            fadeFrames = sampleRate / 100; // 10 ms fade in and out, so there is no click
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 2);
        }

        public WaveFormat WaveFormat { get; }

        public int Read(Span<float> buffer)
        {
            var frames = Math.Min(buffer.Length / 2, totalFrames - frame);
            for (var i = 0; i < frames; i++, frame++)
            {
                var fade = Math.Min(1f, Math.Min(frame, totalFrames - frame) / (float)fadeFrames);
                var value = (float)(Math.Sin(2 * Math.PI * Frequency * frame / sampleRate) * Level * fade);
                buffer[i * 2] = value;
                buffer[i * 2 + 1] = value;
            }

            return frames * 2;
        }

        public void Dispose()
        {
        }
    }
}
