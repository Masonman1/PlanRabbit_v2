using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private static readonly int HoverHook = HookHover();

    private bool _hoverHooked;

    private static int HookHover()
    {
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnHoverLoaded));
        return 0;
    }

    private static void OnHoverLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not SheetView sheet || sheet._hoverHooked)
            return;

        _ = HoverHook;
        sheet._hoverHooked = true;
        sheet.MouseLeave += sheet.OnHoverLeave;
    }

    private void OnHoverLeave(object sender, MouseEventArgs e)
    {
        _pageStroke?.InvalidateVisual();
    }

    private void PaintHover(DrawingContext drawingContext)
    {
        if (ArmedToolId.Length > 0 || _paste is { Armed: true })
            return;

        if (_vertexDragSection is GeometrySection dragged && DraggingSectionPoint(dragged))
            return;

        if (!IsMouseOver)
            return;

        var view = Mouse.GetPosition(this);
        if (OnLegendOverlay(view))
            return;

        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        var page = ViewToPage(view);
        if (!HoverOnPage(page))
            return;

        TryHoveredStoredPoint(scale, out var pointSection, out var pointIndex);
        if (pointSection is not null && pointIndex >= 0)
            return;

        if (!TryNearestSection(page.X, page.Y, out _))
            return;

        var pen = HoverPen(scale);
        if (_nearestEdgeArc)
            DrawArcEdge(drawingContext, pen, _nearestEdgeStart, _nearestEdgeThrough, _nearestEdgeEnd);
        else
            drawingContext.DrawLine(
                pen,
                new Point(_nearestEdgeStart.X, _nearestEdgeStart.Y),
                new Point(_nearestEdgeEnd.X, _nearestEdgeEnd.Y));
    }

    private bool HoverOnPage(GeometryPoint page)
    {
        if (!double.IsFinite(page.X) || !double.IsFinite(page.Y))
            return false;

        if (_frameWidth <= 0 || _frameHeight <= 0)
            return false;

        return page.X >= 0 && page.Y >= 0 && page.X <= _frameWidth && page.Y <= _frameHeight;
    }

    private static Pen HoverPen(double scale)
    {
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        var style = new DashStyle(new DoubleCollection { 8 / scale, 5 / scale }, 0);
        style.Freeze();
        var pen = new Pen(Brushes.Orange, 1) { DashStyle = style };
        pen.Freeze();
        return pen;
    }
}
