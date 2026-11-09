using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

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
        var page = ViewToPage(e.GetPosition(this));
        GeometrySelectWindowClear();

        if (ArmedToolId.Length == 0 && DragViewPixels(x, y, page.X, page.Y) > VertexDragSlop)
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

        _pageStroke?.InvalidateVisual();
    }

    private void PaintSelectWindow(DrawingContext drawingContext)
    {
        if (!_selectWindowDown || ArmedToolId.Length > 0)
            return;

        var page = ViewToPage(Mouse.GetPosition(this));
        if (!double.IsFinite(page.X) || !double.IsFinite(page.Y))
            return;

        if (!double.IsFinite(_selectWindowX) || !double.IsFinite(_selectWindowY))
            return;

        if (DragViewPixels(_selectWindowX, _selectWindowY, page.X, page.Y) <= VertexDragSlop)
            return;

        var fill = new SolidColorBrush(SystemColors.HighlightColor) { Opacity = 0.35 };
        fill.Freeze();
        var pen = new Pen(Brushes.Black, 1);
        pen.Freeze();
        drawingContext.DrawRectangle(
            fill,
            pen,
            RectFromCorners(_selectWindowX, _selectWindowY, page.X, page.Y));
    }

    public void GeometrySelectWindow(double x1, double y1, double x2, double y2)
    {
        if (ArmedToolId.Length > 0)
            return;

        var window = RectFromCorners(x1, y1, x2, y2);

        foreach (var section in Sections)
        {
            if (Selection.Contains(section))
                continue;

            foreach (var point in section.Points)
            {
                if (point.X < window.Left || point.X > window.Right || point.Y < window.Top || point.Y > window.Bottom)
                    continue;

                Selection.Add(section);
                break;
            }
        }
    }
}
