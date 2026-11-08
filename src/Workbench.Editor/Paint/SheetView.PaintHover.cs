using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private static readonly int HoverHook = HookHover();

    private bool _hoverHooked;

    private bool _liveHoverOpen;

    private bool _liveHoverFound;

    private double _liveHoverDistance;

    private bool _liveHoverArc;

    private GeometryPoint _liveHoverStart;

    private GeometryPoint _liveHoverThrough;

    private GeometryPoint _liveHoverEnd;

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

    private bool BeginLiveHover(out GeometryPoint page, out double scale)
    {
        _liveHoverFound = false;
        _liveHoverDistance = double.PositiveInfinity;
        page = default;
        scale = 1;
        _liveHoverOpen = _vertexDragSection is GeometrySection dragged && DraggingSectionPoint(dragged);
        if (!_liveHoverOpen)
            return false;

        page = ViewToPage(Mouse.GetPosition(this));
        ReadCalibrateView(out scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        return true;
    }

    private void NoteLiveHoverRect(GeometryPoint page, double scale, Rect box)
    {
        var leftTop = new GeometryPoint(box.Left, box.Top);
        var rightTop = new GeometryPoint(box.Right, box.Top);
        var rightBottom = new GeometryPoint(box.Right, box.Bottom);
        var leftBottom = new GeometryPoint(box.Left, box.Bottom);
        NoteLiveHoverChord(page, scale, leftTop, rightTop);
        NoteLiveHoverChord(page, scale, rightTop, rightBottom);
        NoteLiveHoverChord(page, scale, rightBottom, leftBottom);
        NoteLiveHoverChord(page, scale, leftBottom, leftTop);
    }

    private void NoteLiveHoverArc(
        GeometryPoint page,
        double scale,
        GeometryPoint start,
        GeometryPoint through,
        GeometryPoint end)
    {
        if (GeometryLength.TrySweep(page.X, page.Y, start, through, end, out _, out _, out _, out var sweep))
            NoteLiveHover(sweep * scale, true, start, through, end);
        else
        {
            NoteLiveHoverChord(page, scale, start, through);
            NoteLiveHoverChord(page, scale, through, end);
        }
    }

    private void NoteLiveHoverChord(GeometryPoint page, double scale, GeometryPoint start, GeometryPoint end)
    {
        NoteLiveHover(DistanceToEdge(page.X, page.Y, start, end, out _) * scale, false, start, start, end);
    }

    private void NoteLiveHover(
        double distance,
        bool arc,
        GeometryPoint start,
        GeometryPoint through,
        GeometryPoint end)
    {
        if (!_liveHoverOpen || !double.IsFinite(distance) || distance >= _liveHoverDistance)
            return;

        _liveHoverDistance = distance;
        _liveHoverFound = true;
        _liveHoverArc = arc;
        _liveHoverStart = start;
        _liveHoverThrough = through;
        _liveHoverEnd = end;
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
