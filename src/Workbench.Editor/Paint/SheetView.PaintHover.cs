using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Data;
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
        if (_paste is { Armed: true })
            return;

        if (ArmedToolId.Length > 0 && (ArmedToolId != LinearToolId || Draft.Points.Count > 0))
            return;

        if (!IsMouseOver)
            return;

        var view = Mouse.GetPosition(this);
        if (OnLegendOverlay(view))
            return;

        var scale = ViewScale();

        var page = ViewToPage(view);
        if (!HoverOnPage(page))
            return;

        if (TryLiveDragHover(scale, out _, out _))
            return;

        TryHoveredStoredPoint(scale, out var pointSection, out var pointIndex, out _);
        if (pointSection is not null && pointIndex >= 0)
            return;

        bool arc;
        GeometryPoint start;
        GeometryPoint through;
        GeometryPoint end;
        if (_liveHoverOpen)
        {
            if (!_liveHoverFound || _liveHoverDistance > SelectReach)
                return;

            arc = _liveHoverArc;
            start = _liveHoverStart;
            through = _liveHoverThrough;
            end = _liveHoverEnd;
        }
        else if (!TryNearestSection(page.X, page.Y, out _))
        {
            return;
        }
        else
        {
            arc = _nearestEdgeArc;
            start = _nearestEdgeStart;
            through = _nearestEdgeThrough;
            end = _nearestEdgeEnd;
        }

        var pen = HoverPen(scale);
        if (arc)
            DrawArcEdge(drawingContext, pen, start, through, end);
        else
            drawingContext.DrawLine(pen, new Point(start.X, start.Y), new Point(end.X, end.Y));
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
        var style = new DashStyle(new DoubleCollection { DashOn / scale, DashOff / scale }, 0);
        style.Freeze();
        var pen = new Pen(Brushes.Orange, new AppPreference().ReadLineWidth() / scale) { DashStyle = style };
        pen.Freeze();
        return pen;
    }
}
