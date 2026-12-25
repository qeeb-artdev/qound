namespace Qound.Core.Devices;

public enum VirtualCableKind
{
    VbCable,
    VoiceMeeter,
    VirtualAudioCable,
}

/// <summary>
/// A detected virtual audio cable: the playback device Qound sends clips to, and the recording device users pick in
/// other apps (with its real Windows display name, Q2 &amp; CLAUDE rule 3).
/// </summary>
public sealed record VirtualMicPair(
    AudioDevice PlaybackDevice,
    AudioDevice? RecordingDevice,
    string OutputDisplayName,
    VirtualCableKind Kind);

/// <summary>
/// Pure virtual-mic detection in priority order: VB-CABLE (exact match or renamed endpoint on the VB-Audio Virtual
/// Cable interface, Q3), then VoiceMeeter, then Virtual Audio Cable (Q2). Never matches CABLE In 16ch or CABLE-A/B.
/// </summary>
public static class VirtualMicFinder
{
    public const string VbCableExactName = "CABLE Input (VB-Audio Virtual Cable)";
    public const string VbCableOutputExactName = "CABLE Output (VB-Audio Virtual Cable)";
    public const string VbCableInterfaceName = "VB-Audio Virtual Cable";
    public const string VbCableOutputShortName = "CABLE Output";

    public static VirtualMicPair? Find(IReadOnlyList<AudioDevice> outputs, IReadOnlyList<AudioDevice> inputs)
    {
        if (FindVbCable(outputs, inputs) is { } vb)
        {
            return vb;
        }

        if (FindVoiceMeeter(outputs, inputs) is { } vm)
        {
            return vm;
        }

        return FindVirtualAudioCable(outputs, inputs);
    }

    public static bool IsVbCableInput(AudioDevice device)
    {
        if (device.Flow != DeviceFlow.Output)
        {
            return false;
        }

        if (string.Equals(device.Name, VbCableExactName, StringComparison.Ordinal))
        {
            return true;
        }

        // Renamed endpoint whose driver interface is still the standard VB-Audio Virtual Cable (Q3).
        if (!string.Equals(device.InterfaceName, VbCableInterfaceName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return !IsExcludedVbAudioVariant(device.Name) && !IsExcludedVbAudioVariant(device.Description);
    }

    /// <summary>
    /// Returns the user-facing recording name for a chosen virtual mic playback device (e.g. "CABLE Output" for
    /// VB-CABLE, or the paired recording device's real Windows name for VoiceMeeter / VAC).
    /// </summary>
    public static string OutputNameFor(AudioDevice playbackDevice, IReadOnlyList<AudioDevice> inputs)
    {
        if (IsVbCableInput(playbackDevice))
        {
            return VbCableOutputShortName;
        }

        var vm = PairVoiceMeeter(playbackDevice, inputs);
        if (vm is not null)
        {
            return vm.OutputDisplayName;
        }

        var vac = PairVirtualAudioCable(playbackDevice, inputs);
        if (vac is not null)
        {
            return vac.OutputDisplayName;
        }

        return playbackDevice.Name;
    }

    private static VirtualMicPair? FindVbCable(IReadOnlyList<AudioDevice> outputs, IReadOnlyList<AudioDevice> inputs)
    {
        var playback = outputs.FirstOrDefault(d => string.Equals(d.Name, VbCableExactName, StringComparison.Ordinal))
            ?? outputs.FirstOrDefault(IsVbCableInput);
        if (playback is null)
        {
            return null;
        }

        var recording = inputs.FirstOrDefault(d => string.Equals(d.Name, VbCableOutputExactName, StringComparison.Ordinal))
            ?? inputs.FirstOrDefault(d =>
                string.Equals(d.InterfaceName, VbCableInterfaceName, StringComparison.OrdinalIgnoreCase)
                && !IsExcludedVbAudioVariant(d.Name)
                && !IsExcludedVbAudioVariant(d.Description));

        return new VirtualMicPair(playback, recording, VbCableOutputShortName, VirtualCableKind.VbCable);
    }

    private static VirtualMicPair? FindVoiceMeeter(IReadOnlyList<AudioDevice> outputs, IReadOnlyList<AudioDevice> inputs)
    {
        var playback = outputs.FirstOrDefault(d => IsVoiceMeeterInput(d) && !d.Name.Contains("Aux", StringComparison.OrdinalIgnoreCase))
            ?? outputs.FirstOrDefault(IsVoiceMeeterInput);
        return playback is null ? null : PairVoiceMeeter(playback, inputs);
    }

    private static VirtualMicPair? PairVoiceMeeter(AudioDevice playback, IReadOnlyList<AudioDevice> inputs)
    {
        if (!IsVoiceMeeterInput(playback))
        {
            return null;
        }

        var isAux = playback.Name.Contains("Aux", StringComparison.OrdinalIgnoreCase);
        var recording = inputs.FirstOrDefault(d =>
                d.Name.Contains("VoiceMeeter", StringComparison.OrdinalIgnoreCase)
                && d.Name.Contains("Output", StringComparison.OrdinalIgnoreCase)
                && d.Name.Contains("Aux", StringComparison.OrdinalIgnoreCase) == isAux)
            ?? inputs.FirstOrDefault(d => d.Name.Contains("VoiceMeeter", StringComparison.OrdinalIgnoreCase));

        var display = recording is not null
            ? ShortDeviceName(recording)
            : isAux ? "VoiceMeeter Aux Output" : "VoiceMeeter Output";
        return new VirtualMicPair(playback, recording, display, VirtualCableKind.VoiceMeeter);
    }

    private static VirtualMicPair? FindVirtualAudioCable(IReadOnlyList<AudioDevice> outputs, IReadOnlyList<AudioDevice> inputs)
    {
        var playback = outputs.FirstOrDefault(IsVirtualAudioCableDevice);
        return playback is null ? null : PairVirtualAudioCable(playback, inputs);
    }

    private static VirtualMicPair? PairVirtualAudioCable(AudioDevice playback, IReadOnlyList<AudioDevice> inputs)
    {
        if (!IsVirtualAudioCableDevice(playback))
        {
            return null;
        }

        var recording = inputs.FirstOrDefault(d =>
                string.Equals(d.Name, playback.Name, StringComparison.OrdinalIgnoreCase))
            ?? inputs.FirstOrDefault(IsVirtualAudioCableDevice);

        var display = recording is not null ? recording.Name : playback.Name;
        return new VirtualMicPair(playback, recording, display, VirtualCableKind.VirtualAudioCable);
    }

    private static bool IsExcludedVbAudioVariant(string text) =>
        text.Contains("16ch", StringComparison.OrdinalIgnoreCase)
        || text.Contains("CABLE-A", StringComparison.OrdinalIgnoreCase)
        || text.Contains("CABLE-B", StringComparison.OrdinalIgnoreCase)
        || text.Contains("CABLE-C", StringComparison.OrdinalIgnoreCase)
        || text.Contains("CABLE-D", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Hi-Fi", StringComparison.OrdinalIgnoreCase);

    private static bool IsVoiceMeeterInput(AudioDevice device) =>
        device.Flow == DeviceFlow.Output
        && (device.Name.Contains("VoiceMeeter", StringComparison.OrdinalIgnoreCase)
            || device.InterfaceName.Contains("VoiceMeeter", StringComparison.OrdinalIgnoreCase))
        && (device.Name.Contains("Input", StringComparison.OrdinalIgnoreCase)
            || device.Description.Contains("Input", StringComparison.OrdinalIgnoreCase));

    private static bool IsVirtualAudioCableDevice(AudioDevice device) =>
        device.Name.Contains("Virtual Audio Cable", StringComparison.OrdinalIgnoreCase)
        || device.InterfaceName.Contains("Virtual Audio Cable", StringComparison.OrdinalIgnoreCase);

    private static string ShortDeviceName(AudioDevice device)
    {
        if (!string.IsNullOrWhiteSpace(device.Description))
        {
            return device.Description;
        }

        var paren = device.Name.IndexOf(" (", StringComparison.Ordinal);
        return paren > 0 ? device.Name[..paren] : device.Name;
    }
}
