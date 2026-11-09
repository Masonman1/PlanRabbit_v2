using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Workbench.Editor;

public partial class SheetView
{
    private void OpenContextMenu(MouseButtonEventArgs e, MenuItem first, MenuItem second)
    {
        var menu = new ContextMenu();
        menu.Items.Add(first);
        menu.Items.Add(second);
        menu.PlacementTarget = this;
        menu.Placement = PlacementMode.MousePoint;
        menu.IsOpen = true;
        e.Handled = true;
    }
}
