using NAudio.Wave;
using Qound.Core.Audio;

namespace Qound.Tests.Audio;

public sealed class OutputBusSwapTests
{
    [Fact]
    public void Playing_clip_continues_on_new_renderer_and_old_renderer_is_disposed()
    {
        var first = new FakeRenderer(48000);
        var second = new FakeRenderer(48000);
        using var bus = new OutputBus(first);
        bus.Start();

        var provider = new FiniteProvider(48000, frames: 1000, level: 0.5f);
        bus.Add(provider);

        // First renderer gets first 400 frames
        var part1 = first.Pull(400);
        Assert.All(part1, s => Assert.Equal(0.5f, s, 1e-5f));
        Assert.Equal(600, provider.FramesLeft);

        // Swap renderer mid-clip
        bus.SwapRenderer(second);

        Assert.True(first.Disposed);
        Assert.Equal(1, second.StartCount);
        Assert.Equal(600, provider.FramesLeft);

        // Second renderer gets remaining 600 frames and then silence (no restart!)
        var part2 = second.Pull(600);
        Assert.All(part2, s => Assert.Equal(0.5f, s, 1e-5f));
        Assert.Equal(0, provider.FramesLeft);

        var tail = second.Pull(10);
        Assert.All(tail, s => Assert.Equal(0f, s, 1e-5f));
    }

    private sealed class FiniteProvider(int sampleRate, int frames, float level) : ISampleProvider
    {
        public int FramesLeft { get; private set; } = frames;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 2);

        public int Read(Span<float> buffer)
        {
            var toRead = Math.Min(FramesLeft, buffer.Length / 2);
            if (toRead <= 0)
            {
                return 0;
            }

            buffer[..(toRead * 2)].Fill(level);
            FramesLeft -= toRead;
            return toRead * 2;
        }
    }
}
