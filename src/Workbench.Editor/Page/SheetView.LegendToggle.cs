using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _legendOn = false;

    private bool _legendToggleHooked;

    private void ArmLegendToggle()
    {
        if (_legendToggleHooked)
            return;

        _legendToggleHooked = true;
        PreviewMouseRightButtonUp += OnLegendToggleUp;
    }

    private void OnLegendToggleUp(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Right)
            return;

        var view = e.GetPosition(this);
        if (OnLegendOverlay(view))
            return;

        var page = ViewToPage(view);
        if (HitContextVertex(page.X, page.Y, out _, out _))
            return;

        if (HitEdgeVertex(page.X, page.Y) || HitContextEdge(page.X, page.Y, out _, out _, out _))
            return;

        var menu = new ContextMenu();
        var item = new MenuItem { Header = "Legend" };
        item.Click += (_, _) => SetLegendOn(!_legendOn);
        menu.Items.Add(item);
        menu.PlacementTarget = this;
        menu.Placement = PlacementMode.MousePoint;
        menu.IsOpen = true;
        e.Handled = true;
    }

    private void SetLegendOn(bool on)
    {
        _legendOn = on;
        ShowLegend();
    }

    private bool OnLegendOverlay(Point view)
    {
        if (_legend is null || _legend.Visibility != Visibility.Visible)
            return false;

        var hit = InputHitTest(view) as DependencyObject;
        while (hit is not null)
        {
            if (ReferenceEquals(hit, _legend))
                return true;

            hit = VisualTreeHelper.GetParent(hit);
        }

        return false;
    }
}
