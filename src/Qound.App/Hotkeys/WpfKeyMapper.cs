using System.Windows.Input;
using Qound.Core.Hotkeys;

namespace Qound.App.Hotkeys;

/// <summary>Converts WPF key press events into Core <see cref="HotkeyModifiers"/> and <see cref="HotkeyKey"/>.</summary>
public static class WpfKeyMapper
{
    public static (HotkeyModifiers Modifiers, HotkeyKey Key) FromKeyEvent(KeyEventArgs e)
    {
        var wpfKey = e.Key == Key.System ? e.SystemKey : e.Key;
        if (wpfKey is Key.None or Key.DeadCharProcessed or Key.ImeProcessed)
        {
            return (HotkeyModifiers.None, HotkeyKey.None);
        }

        var mods = HotkeyModifiers.None;
        var current = Keyboard.Modifiers;
        if (current.HasFlag(ModifierKeys.Control))
        {
            mods |= HotkeyModifiers.Control;
        }

        if (current.HasFlag(ModifierKeys.Alt))
        {
            mods |= HotkeyModifiers.Alt;
        }

        if (current.HasFlag(ModifierKeys.Shift))
        {
            mods |= HotkeyModifiers.Shift;
        }

        if (current.HasFlag(ModifierKeys.Windows)
            || Keyboard.IsKeyDown(Key.LWin)
            || Keyboard.IsKeyDown(Key.RWin))
        {
            mods |= HotkeyModifiers.Win;
        }

        var vk = KeyInterop.VirtualKeyFromKey(wpfKey);
        return (mods, Enum.IsDefined(typeof(HotkeyKey), vk) ? (HotkeyKey)vk : HotkeyKey.None);
    }
}
