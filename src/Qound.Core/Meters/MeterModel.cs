namespace Qound.Core.Meters;

public enum MeterZone
{
    Green,
    Yellow,
    Red,
}

/// <summary>Snapshot of one striped level meter: how many stripes are lit and which single peak stripe is held.</summary>
/// <param name="LitCount">0 to 24 stripes lit from left to right.</param>
/// <param name="PeakIndex">0-based index of the held peak stripe, or -1 when silent.</param>
public readonly record struct MeterReading(int LitCount, int PeakIndex)
{
    public static MeterReading Silent { get; } = new(0, -1);
}

/// <summary>
/// Pure striped level meter model (DESIGN "Level meter"): 24 stripes mapped linearly across -60 to 0 dBFS, colour
/// thresholds at 65% (green/yellow) and 85% (yellow/red), with a 1.5 s peak hold mark.
/// </summary>
public sealed class MeterModel
{
    public const int StripeCount = 24;
    public const double MinDb = -60d;
    public static readonly TimeSpan PeakHoldDuration = TimeSpan.FromMilliseconds(1500);

    private readonly TimeProvider time;
    private int heldPeakIndex = -1;
    private DateTimeOffset peakHeldUntil = DateTimeOffset.MinValue;

    public MeterModel(TimeProvider time) => this.time = time;

    public MeterReading Current { get; private set; } = MeterReading.Silent;

    /// <summary>Colour zone for a 0-based stripe index: 0..65% Green, 65..85% Yellow, 85..100% Red.</summary>
    public static MeterZone ZoneForStripe(int index)
    {
        var fraction = (index + 1d) / StripeCount;
        if (fraction <= 0.65d)
        {
            return MeterZone.Green;
        }

        return fraction <= 0.85d ? MeterZone.Yellow : MeterZone.Red;
    }

    /// <summary>Converts linear amplitude (0..1+) to 0..24 lit stripes using -60..0 dBFS.</summary>
    public static int StripesForAmplitude(float amplitude)
    {
        if (amplitude <= 0f)
        {
            return 0;
        }

        if (amplitude >= 1f)
        {
            return StripeCount;
        }

        var db = 20d * Math.Log10(amplitude);
        if (db <= MinDb)
        {
            return 0;
        }

        var normalized = (db - MinDb) / (0d - MinDb);
        return Math.Clamp((int)Math.Round(normalized * StripeCount), 0, StripeCount);
    }

    /// <summary>Feeds a new linear peak sample and updates lit stripes and the 1.5 s peak-hold stripe.</summary>
    public MeterReading Update(float amplitude)
    {
        var now = time.GetUtcNow();
        var lit = StripesForAmplitude(amplitude);
        var currentPeak = lit > 0 ? lit - 1 : -1;

        if (currentPeak >= heldPeakIndex && currentPeak >= 0)
        {
            heldPeakIndex = currentPeak;
            peakHeldUntil = now + PeakHoldDuration;
        }
        else if (now >= peakHeldUntil)
        {
            heldPeakIndex = currentPeak;
            peakHeldUntil = currentPeak >= 0 ? now + PeakHoldDuration : DateTimeOffset.MinValue;
        }

        Current = new MeterReading(lit, heldPeakIndex);
        return Current;
    }

    public void Reset()
    {
        heldPeakIndex = -1;
        peakHeldUntil = DateTimeOffset.MinValue;
        Current = MeterReading.Silent;
    }
}
