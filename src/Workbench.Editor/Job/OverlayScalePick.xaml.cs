using System.Windows;
using System.Windows.Controls;

namespace Workbench.Editor;

public partial class OverlayScalePick : Window
{
    private string _mode = "";

    public OverlayScalePick()
    {
        InitializeComponent();
    }

    public string Mode => _mode;

    public static bool TryShow(Window owner, out string mode)
    {
        mode = "";
        var dialog = new OverlayScalePick
        {
            Owner = owner
        };
        if (dialog.ShowDialog() != true)
            return false;

        mode = dialog.Mode;
        return mode.Length > 0;
    }

    private void Pick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Content is not string mode)
            return;

        _mode = mode;
        DialogResult = true;
    }
}
