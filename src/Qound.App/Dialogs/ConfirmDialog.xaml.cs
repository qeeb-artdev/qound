using System.Windows;
using System.Windows.Controls;

namespace Qound.App.Dialogs;

public partial class ConfirmDialog : UserControl
{
    public ConfirmDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => ConfirmButton.Focus();
    }
}
