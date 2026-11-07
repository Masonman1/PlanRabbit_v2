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

        if (!TryHoverSegment(page, scale, out var segment))
            return;

        var pen = HoverPen(scale);
        if (segment.Arc)
            DrawArcEdge(drawingContext, pen, segment.Start, segment.Through, segment.End);
        else
            drawingContext.DrawLine(
                pen,
                new Point(segment.Start.X, segment.Start.Y),
                new Point(segment.End.X, segment.End.Y));
    }

    private bool HoverOnPage(GeometryPoint page)
    {
        if (!double.IsFinite(page.X) || !double.IsFinite(page.Y))
            return false;

        if (_frameWidth <= 0 || _frameHeight <= 0)
            return false;

        return page.X >= 0 && page.Y >= 0 && page.X <= _frameWidth && page.Y <= _frameHeight;
    }

    private bool TryHoverSegment(GeometryPoint page, double scale, out HoverSegment segment)
    {
        segment = default;
        var best = double.PositiveInfinity;
        var chosen = default(HoverSegment);
        var found = false;
        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            var index = 1;
            while (index < section.Points.Count)
            {
                if (index + 1 < section.Points.Count && ArcEdgePair(section.EdgeFlags, index - 1))
                {
                    var start = DragPoint(section, index - 1);
                    var through = DragPoint(section, index);
                    var end = DragPoint(section, index + 1);
                    if (start.X == end.X && start.Y == end.Y)
                    {
                        Consider(CircleDistance(page, start, through, scale), true, start, through, end);
                    }
                    else if (TryArcGeometry(start, through, end, out var geometry))
                    {
                        Consider(PathDistance(page, geometry, scale), true, start, through, end);
                    }
                    else
                    {
                        Consider(LineDistance(page, start, through, scale), false, start, start, through);
                        Consider(LineDistance(page, through, end, scale), false, through, through, end);
                    }

                    index += 2;
                    continue;
                }

                var a = DragPoint(section, index - 1);
                var b = DragPoint(section, index);
                Consider(LineDistance(page, a, b, scale), false, a, a, b);
                index++;
            }
        }

        if (!found || best > SelectReach)
            return false;

        segment = chosen;
        return true;

        void Consider(double distance, bool arc, GeometryPoint start, GeometryPoint through, GeometryPoint end)
        {
            if (!double.IsFinite(distance) || distance >= best)
                return;

            best = distance;
            found = true;
            chosen = new HoverSegment(arc, start, through, end);
        }
    }

    private static double LineDistance(GeometryPoint page, GeometryPoint start, GeometryPoint end, double scale)
    {
        if (start.X == end.X && start.Y == end.Y)
            return double.PositiveInfinity;

        var distance = DistanceToEdge(page.X, page.Y, start, end) * scale;
        return double.IsFinite(distance) ? distance : double.PositiveInfinity;
    }

    private static double CircleDistance(GeometryPoint page, GeometryPoint start, GeometryPoint through, double scale)
    {
        var dx = through.X - start.X;
        var dy = through.Y - start.Y;
        var diameter = Math.Sqrt((dx * dx) + (dy * dy));
        if (diameter <= 0 || !double.IsFinite(diameter))
            return double.PositiveInfinity;

        var centerX = (start.X + through.X) / 2;
        var centerY = (start.Y + through.Y) / 2;
        var radialX = page.X - centerX;
        var radialY = page.Y - centerY;
        var radial = Math.Sqrt((radialX * radialX) + (radialY * radialY));
        var distance = Math.Abs(radial - (diameter / 2)) * scale;
        return double.IsFinite(distance) ? distance : double.PositiveInfinity;
    }

    private static double PathDistance(GeometryPoint page, PathGeometry geometry, double scale)
    {
        var tolerance = 1 / scale;
        if (tolerance < 0.25 || !double.IsFinite(tolerance))
            tolerance = 0.25;

        var flat = geometry.GetFlattenedPathGeometry(tolerance, ToleranceType.Absolute);
        var best = double.PositiveInfinity;
        foreach (var figure in flat.Figures)
        {
            var cursor = figure.StartPoint;
            foreach (var piece in figure.Segments)
            {
                if (piece is PolyLineSegment poly)
                {
                    foreach (var point in poly.Points)
                    {
                        best = Nearer(best, page, cursor, point, scale);
                        cursor = point;
                    }
                }
                else if (piece is LineSegment line)
                {
                    best = Nearer(best, page, cursor, line.Point, scale);
                    cursor = line.Point;
                }
            }
        }

        return best;
    }

    private static double Nearer(double best, GeometryPoint page, Point start, Point end, double scale)
    {
        var distance = DistanceToEdge(
            page.X,
            page.Y,
            new GeometryPoint(start.X, start.Y),
            new GeometryPoint(end.X, end.Y)) * scale;
        if (double.IsFinite(distance) && distance < best)
            return distance;

        return best;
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

    private readonly struct HoverSegment
    {
        public HoverSegment(bool arc, GeometryPoint start, GeometryPoint through, GeometryPoint end)
        {
            Arc = arc;
            Start = start;
            Through = through;
            End = end;
        }

        public bool Arc { get; }

        public GeometryPoint Start { get; }

        public GeometryPoint Through { get; }

        public GeometryPoint End { get; }
    }
}
