using System.Windows.Input;

namespace Workbench.Editor;

public partial class SheetView
{
    private void OnSelectControlClick(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left || e.ClickCount != 1)
            return;

        if (Keyboard.Modifiers != ModifierKeys.Control)
            return;

        var view = e.GetPosition(this);
        if (_calibrating || OnLegendOverlay(view) || ArmedToolId.Length > 0)
            return;

        var page = ToPage(view);
        GeometrySelectControlClick(page.X, page.Y);
        _pageStroke?.InvalidateVisual();
    }

    public void GeometrySelectControlClick(double x, double y)
    {
        if (ArmedToolId.Length > 0)
            return;

        if (!TryNearestSection(x, y, out var nearest) || nearest is null || Selection.Contains(nearest))
            return;

        Selection.Add(nearest);
    }
}
