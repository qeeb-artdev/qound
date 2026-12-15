using NAudio.Wave;

namespace Qound.Core.Audio;

/// <summary>
/// Passes samples through and keeps the largest absolute sample since the last <see cref="Take"/>. The audio thread
/// does one compare-and-swap per buffer; nothing is allocated and nothing is locked.
/// </summary>
internal sealed class PeakTap : ISampleProvider
{
    private readonly ISampleProvider source;

    // The peak's float bits. Positive floats keep their order as ints, so a max on the bits is a max on the values.
    private int peakBits;

    public PeakTap(ISampleProvider source) => this.source = source;

    public WaveFormat WaveFormat => source.WaveFormat;

    public int Read(Span<float> buffer)
    {
        var read = source.Read(buffer);
        var peak = 0f;
        for (var i = 0; i < read; i++)
        {
            var value = Math.Abs(buffer[i]);
            if (value > peak)
            {
                peak = value;
            }
        }

        var bits = BitConverter.SingleToInt32Bits(peak);
        var current = Volatile.Read(ref peakBits);
        while (bits > current)
        {
            var seen = Interlocked.CompareExchange(ref peakBits, bits, current);
            if (seen == current)
            {
                break;
            }

            current = seen;
        }

        return read;
    }

    /// <summary>The peak since the last call, then starts again from 0.</summary>
    public float Take() => BitConverter.Int32BitsToSingle(Interlocked.Exchange(ref peakBits, 0));
}
