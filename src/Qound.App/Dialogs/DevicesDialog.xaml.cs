using System.Windows.Controls;

namespace Qound.App.Dialogs;

public partial class DevicesDialog : UserControl
{
    public DevicesDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => SpeakerBox.Focus();
    }
}
