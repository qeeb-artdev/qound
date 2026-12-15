namespace Qound.Core.Settings;

/// <summary>Noise cancellation for the real mic voice. Never applied to clips.</summary>
public enum NoiseCancellation
{
    /// <summary>No noise cancellation.</summary>
    Off,

    /// <summary>RNNoise, about 10 ms of delay. The default.</summary>
    Standard,

    /// <summary>DeepFilterNet, about 40 ms of delay and more CPU.</summary>
    HighQuality,
}
