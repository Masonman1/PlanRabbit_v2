using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double SelectReach = 8;

    private bool _selectClickOpen;

    private double _selectClickX;

    private double _selectClickY;

    public List<GeometrySection> Selection { get; } = new();

    private void OnSelectClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        if (e.Handled || e.ClickCount != 1 || Keyboard.Modifiers != ModifierKeys.None)
        {
            _selectClickOpen = false;
            return;
        }

        var view = e.GetPosition(this);
        if (_calibrating || OnLegendOverlay(view))
        {
            _selectClickOpen = false;
            return;
        }

        var page = ToPage(view);
        if (ArmedToolId.Length > 0)
        {
            _selectClickOpen = false;
            return;
        }

        if (TryNearestSection(page.X, page.Y, out _))
        {
            _selectClickOpen = false;
            GeometrySelectClick(page.X, page.Y);
            InvalidateOverlay();
            return;
        }

        // A miss waits for mouse-up so a drag can add without clearing first.
        _selectClickOpen = true;
        _selectClickX = page.X;
        _selectClickY = page.Y;
    }

    private void OnSelectClickUp(object sender, MouseButtonEventArgs e)
    {
        if (!_selectClickOpen || e.ChangedButton != MouseButton.Left)
            return;

        var x = _selectClickX;
        var y = _selectClickY;
        _selectClickOpen = false;
        var page = ToPage(e.GetPosition(this));
        if (ViewPixels(x, y, page.X, page.Y) > VertexDragSlop)
            return;

        GeometrySelectClick(x, y);
        InvalidateOverlay();
    }

    private void OnSelectClickLost(object sender, MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            _selectClickOpen = false;
    }

    public void GeometrySelectClick(double x, double y)
    {
        if (ArmedToolId.Length > 0)
            return;

        var modifiers = Keyboard.Modifiers;
        var control = (modifiers & ModifierKeys.Control) != 0;
        var shift = (modifiers & ModifierKeys.Shift) != 0;
        if (!TryNearestSection(x, y, out var nearest) || nearest is null)
        {
            GeometrySelectClear(control, shift);
            return;
        }

        if (control || shift)
            return;

        Selection.Clear();
        Selection.Add(nearest);
    }
}
