using System.Windows.Input;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _selectWindowCaptured;

    private double _selectWindowX;

    private double _selectWindowY;

    private bool _selectWindowDown;

    private void OnSelectWindowDown(object sender, MouseButtonEventArgs e)
    {
        _selectWindowDown = false;
        _selectWindowCaptured = false;
        if (e.Handled || e.ChangedButton != MouseButton.Left || e.ClickCount != 1)
            return;

        if (Keyboard.Modifiers != ModifierKeys.None)
            return;

        var view = e.GetPosition(this);
        if (_calibrating || OnLegendOverlay(view))
            return;

        var page = ToPage(view);
        if (TryNearestSection(page.X, page.Y, out _) || HitDragVertex(page.X, page.Y, out _, out _))
            return;

        _selectWindowDown = true;
        _selectWindowX = page.X;
        _selectWindowY = page.Y;
        _selectWindowCaptured = CaptureMouse();
        InvalidateOverlay();
    }

    private void OnSelectWindowUp(object sender, MouseButtonEventArgs e)
    {
        if (!_selectWindowDown || e.ChangedButton != MouseButton.Left)
            return;

        var x = _selectWindowX;
        var y = _selectWindowY;
        var page = ToPage(e.GetPosition(this));
        GeometrySelectWindowClear();

        if (ViewPixels(x, y, page.X, page.Y) > VertexDragSlop)
            GeometrySelectWindow(x, y, page.X, page.Y);
    }

    private void OnSelectWindowLost(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
            return;

        GeometrySelectWindowClear();
    }

    public void GeometrySelectWindowClear()
    {
        var captured = _selectWindowCaptured;
        _selectWindowDown = false;
        _selectWindowCaptured = false;
        if (captured && IsMouseCaptured)
            ReleaseMouseCapture();

        InvalidateOverlay();
    }

    public void GeometrySelectWindow(double x1, double y1, double x2, double y2)
    {
        var window = RectFromCorners(x1, y1, x2, y2);
        var chosen = SelectedSections();
        foreach (var section in Sections)
        {
            if (SelectionOwns(section))
                continue;

            foreach (var point in section.Points)
            {
                if (point.X < window.Left || point.X > window.Right || point.Y < window.Top || point.Y > window.Bottom)
                    continue;

                chosen.Add(section);
                break;
            }
        }

        SetSelection(SelectionFactFrom(chosen));
    }
}
