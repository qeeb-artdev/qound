namespace Qound.Core.Audio;

/// <summary>Opens the two outputs Qound plays clips to.</summary>
public interface IOutputFactory
{
    /// <summary>Opens the Speaker (what the user hears, "Personal").</summary>
    IAudioRenderer OpenSpeaker();

    /// <summary>Opens the Virtual Mic ("CABLE Input", what others hear). Returns null if it is not installed.</summary>
    IAudioRenderer? OpenVirtualMic();
}
