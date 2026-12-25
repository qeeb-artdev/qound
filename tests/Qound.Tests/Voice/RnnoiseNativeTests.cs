using Qound.Core.Voice;

namespace Qound.Tests.Voice;

public sealed class NativeTestFactAttribute : FactAttribute
{
    public const string Variable = "QOUND_NATIVE_TEST";

    public NativeTestFactAttribute()
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable(Variable) != "1")
        {
            Skip = $"Requires native DLLs in runtimes/win-x64/native. Set {Variable}=1 on Windows to run.";
        }
    }
}

[Trait("Category", "Native")]
public sealed class RnnoiseNativeTests
{
    [NativeTestFact]
    public void Loads_and_reduces_white_noise_by_at_least_10_dB()
    {
        var (suppressor, load) = RnnoiseSuppressor.TryCreate(AppContext.BaseDirectory);
        Assert.NotNull(suppressor);
        Assert.Equal(NativeLoadStatus.Available, load.Status);

        using (suppressor)
        {
            var rng = new Random(42);
            var input = new float[RnnoiseSuppressor.ExpectedFrameSize];
            var output = new float[RnnoiseSuppressor.ExpectedFrameSize];
            double inPower = 0;
            double outPower = 0;

            for (var f = 0; f < 100; f++)
            {
                for (var i = 0; i < input.Length; i++)
                {
                    input[i] = (float)((rng.NextDouble() * 2.0 - 1.0) * 0.1);
                }

                suppressor.Process(input, output);
                if (f >= 20)
                {
                    for (var i = 0; i < input.Length; i++)
                    {
                        inPower += input[i] * input[i];
                        outPower += output[i] * output[i];
                    }
                }
            }

            var reductionDb = 10.0 * Math.Log10(inPower / Math.Max(outPower, 1e-12));
            Assert.True(reductionDb >= 10.0, $"Expected >= 10 dB white noise reduction, got {reductionDb:F1} dB.");
        }
    }
}
