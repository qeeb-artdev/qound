using Qound.Core.Settings;

namespace Qound.Core.Presentation;

/// <summary>What the sidebar status card can say about the virtual mic.</summary>
public enum StatusCardState
{
    /// <summary>CABLE Input is there. Becomes "Live" once Mic Voice really runs (piece 7).</summary>
    Ready,

    /// <summary>No virtual mic has been found.</summary>
    NoVirtualMic,

    /// <summary>The virtual mic was there and disappeared. Needs device watching (piece 6).</summary>
    VirtualMicNotFound,
}

/// <summary>The status card's text, exactly as shown.</summary>
/// <param name="Label">The small caramel label at the top.</param>
/// <param name="Title">The device name, or the problem.</param>
/// <param name="Detail">The line under the title, or null for none.</param>
/// <param name="IsOk">True shows the green dot.</param>
public sealed record StatusCardText(string Label, string Title, string? Detail, bool IsOk)
{
    /// <summary>The card's text for a state and the chosen noise cancellation.</summary>
    public static StatusCardText For(StatusCardState state, NoiseCancellation noise) => state switch
    {
        StatusCardState.Ready => new("Virtual mic", "CABLE Output", "Ready · " + NoiseLabel(noise), IsOk: true),
        StatusCardState.VirtualMicNotFound => new("Virtual mic", "Virtual mic not found", null, IsOk: false),
        _ => new("Virtual mic", "No virtual mic", null, IsOk: false),
    };

    /// <summary>"NC Off", "NC Standard" or "NC High quality".</summary>
    public static string NoiseLabel(NoiseCancellation noise) => noise switch
    {
        NoiseCancellation.Off => "NC Off",
        NoiseCancellation.HighQuality => "NC High quality",
        _ => "NC Standard",
    };
}
