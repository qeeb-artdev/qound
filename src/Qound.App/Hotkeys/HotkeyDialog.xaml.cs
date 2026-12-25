using System.Windows.Controls;
using System.Windows.Input;

namespace Qound.App.Hotkeys;

public partial class HotkeyDialog : UserControl
{
    public HotkeyDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => KeyBox.Focus();
    }

    private void OnKeyBoxMouseDown(object sender, MouseButtonEventArgs e) => KeyBox.Focus();

    private void OnDialogPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not HotkeyDialogViewModel vm)
        {
            return;
        }

        var (mods, key) = WpfKeyMapper.FromKeyEvent(e);
        if (key == Core.Hotkeys.HotkeyKey.Escape)
        {
            e.Handled = true;
            vm.HandleKey(mods, key);
            return;
        }

        if (!KeyBox.IsKeyboardFocused)
        {
            return;
        }

        // Block keys from reaching other controls while capturing a hotkey.
        e.Handled = true;
        if (key != Core.Hotkeys.HotkeyKey.None)
        {
            vm.HandleKey(mods, key);
        }
    }
}
