using System.Windows.Controls;

namespace Qound.App.Shell;

public partial class CloseToTrayDialog : UserControl
{
    public CloseToTrayDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => GotItButton.Focus();
    }
}
