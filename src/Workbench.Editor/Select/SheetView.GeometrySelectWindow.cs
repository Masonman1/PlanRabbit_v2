using System.Windows;
using System.Windows.Input;

namespace Workbench.Editor;

public partial class SheetView
{
    private static readonly int SelectWindowHook = HookSelectWindow();

    private bool _selectWindowHooked;

    private bool _selectWindowDown;

    private bool _selectWindowCaptured;

    private double _selectWindowX;

    private double _selectWindowY;

    private static int HookSelectWindow()
    {
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnSelectWindowLoaded));
        return 0;
    }

    private static void OnSelectWindowLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not SheetView sheet || sheet._selectWindowHooked)
            return;

        _ = SelectWindowHook;
        sheet._selectWindowHooked = true;
        sheet.PreviewMouseLeftButtonDown += sheet.OnSelectWindowDown;
        sheet.PreviewMouseLeftButtonUp += sheet.OnSelectWindowUp;
        sheet.LostMouseCapture += sheet.OnSelectWindowLost;
    }

    private void OnSelectWindowDown(object sender, MouseButtonEventArgs e)
    {
        _selectWindowDown = false;
        _selectWindowCaptured = false;
        if (e.Handled || e.ChangedButton != MouseButton.Left || e.ClickCount != 1)
            return;

        if (Keyboard.Modifiers != ModifierKeys.None || ArmedToolId.Length > 0)
            return;

        var view = e.GetPosition(this);
        if (_calibrating || OnLegendOverlay(view))
            return;

        var page = ViewToPage(view);
        if (TryNearestSection(page.X, page.Y, out _) || HitDragVertex(page.X, page.Y, out _, out _))
            return;

        _selectWindowDown = true;
        _selectWindowX = page.X;
        _selectWindowY = page.Y;
        _selectWindowCaptured = CaptureMouse();
    }

    private void OnSelectWindowUp(object sender, MouseButtonEventArgs e)
    {
        if (!_selectWindowDown || e.ChangedButton != MouseButton.Left)
            return;

        var x = _selectWindowX;
        var y = _selectWindowY;
        var captured = _selectWindowCaptured;
        _selectWindowDown = false;
        _selectWindowCaptured = false;
        var page = ViewToPage(e.GetPosition(this));
        if (captured && IsMouseCaptured)
            ReleaseMouseCapture();

        if (ArmedToolId.Length > 0 || DragViewPixels(x, y, page.X, page.Y) <= VertexDragSlop)
            return;

        GeometrySelectWindow(x, y, page.X, page.Y);
        _pageStroke?.InvalidateVisual();
    }

    private void OnSelectWindowLost(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
            return;

        _selectWindowDown = false;
        _selectWindowCaptured = false;
    }

    public void GeometrySelectWindow(double x1, double y1, double x2, double y2)
    {
        if (ArmedToolId.Length > 0)
            return;

        var left = Math.Min(x1, x2);
        var right = Math.Max(x1, x2);
        var top = Math.Min(y1, y2);
        var bottom = Math.Max(y1, y2);

        foreach (var section in Sections)
        {
            if (Selection.Contains(section))
                continue;

            foreach (var point in section.Points)
            {
                if (point.X < left || point.X > right || point.Y < top || point.Y > bottom)
                    continue;

                Selection.Add(section);
                break;
            }
        }
    }
}
