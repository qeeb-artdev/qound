namespace Qound.Core.Hotkeys;

public enum RegisterResult
{
    Ok,
    TakenByOtherApp,
}

/// <summary>Registers and unregisters global hotkeys with the OS.</summary>
public interface IHotkeyRegistrar
{
    /// <summary>Raised when a registered hotkey is pressed. Argument is the registration id.</summary>
    event EventHandler<int>? Pressed;

    RegisterResult TryRegister(int id, KeyChord chord);

    void Unregister(int id);

    /// <summary>Probes whether <paramref name="chord"/> is already registered by Windows or another app.</summary>
    bool IsTakenByOtherApp(KeyChord chord);
}
