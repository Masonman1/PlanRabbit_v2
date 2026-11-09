using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private DispatcherTimer? _march;

    private bool _marchHooked;

    private IReadOnlyList<GeometrySection>? _rowSections;

    private Dictionary<GeometrySection, Brush>? _rowBrush;

    public void PaintSections(DrawingContext drawingContext)
    {
        ClearLiveDragCache();
        NotePaintedSections();
        NotePaintedHover();
        var plain = new Pen(Brushes.Black, 1);
        plain.Freeze();
        var chosen = new Pen(Brushes.Green, 1);
        chosen.Freeze();
        var march = ArmedToolId.Length == 0 && Selection.Count > 0;
        DashStyle? marching = null;
        if (march)
        {
            marching = MarchingDash(ViewScale());
        }

        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            Pen pen;
            if (!Selection.Contains(section))
                pen = plain;
            else if (marching is DashStyle dash)
                pen = MarchPen(section, dash);
            else
                pen = chosen;

            if (TryLiveDragRect(section, out var box) || (!DraggingSectionPoint(section) && TryStoredBox(section, out box)))
            {
                drawingContext.DrawRectangle(null, pen, box);
                continue;
            }

            foreach (var step in GeometryLength.Walk(section.Points, section.EdgeFlags))
            {
                if (step.Arc)
                {
                    var arcStart = DragPoint(section, step.Edge);
                    var arcThrough = DragPoint(section, step.Edge + 1);
                    var arcEnd = DragPoint(section, step.Edge + 2);
                    DrawArcEdge(drawingContext, pen, arcStart, arcThrough, arcEnd);
                    continue;
                }

                var start = DragPoint(section, step.Edge);
                var end = DragPoint(section, step.Edge + 1);
                drawingContext.DrawLine(pen, new Point(start.X, start.Y), new Point(end.X, end.Y));
            }
        }

        PaintHover(drawingContext);
        PaintSelectWindow(drawingContext);
        DriveMarch(march);
    }

    private static DashStyle MarchingDash(double scale)
    {
        var dash = DashOn / scale;
        var gap = DashOff / scale;
        var period = dash + gap;
        var offset = (Environment.TickCount64 / 1000.0) * (48 / scale) % period;
        if (offset < 0)
            offset += period;

        var style = new DashStyle(new DoubleCollection { dash, gap }, offset);
        style.Freeze();
        return style;
    }

    private Pen MarchPen(GeometrySection section, DashStyle dash)
    {
        var pen = new Pen(RowBrush(section), 1) { DashStyle = dash };
        pen.Freeze();
        return pen;
    }

    private Brush RowBrush(GeometrySection section)
    {
        if (!RowCacheCovers())
            LoadRowBrushes();

        if (_rowBrush is not null && _rowBrush.TryGetValue(section, out var brush))
            return brush;

        return Brushes.Black;
    }

    private bool RowCacheCovers()
    {
        return ReferenceEquals(_rowSections, Sections) && _rowBrush is not null;
    }

    private void LoadRowBrushes()
    {
        var store = JobGeometryStore();
        if (store is null)
        {
            _rowSections = null;
            _rowBrush = null;
            return;
        }

        IReadOnlyList<GeometryInstance> instances;
        try
        {
            instances = store.LoadJob();
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            _rowSections = null;
            _rowBrush = null;
            return;
        }

        var brushes = new Dictionary<GeometrySection, Brush>();
        foreach (var section in Sections)
        {
            Brush? brush = null;
            foreach (var instance in instances)
            {
                foreach (var stored in instance.Sections)
                {
                    if (!SameStoredSection(stored, section))
                        continue;

                    brush = string.IsNullOrWhiteSpace(instance.Color)
                        ? Brushes.Green
                        : ListRowFormat.Swatch(instance.Color);
                    break;
                }

                if (brush is not null)
                    break;
            }

            if (brush is not null)
                brushes[section] = brush;
        }

        _rowSections = Sections;
        _rowBrush = brushes;
    }

    private void DriveMarch(bool march)
    {
        if (!march || _pageStroke is null || _pageStroke.Visibility != Visibility.Visible)
        {
            _march?.Stop();
            return;
        }

        if (!_marchHooked)
        {
            _marchHooked = true;
            Unloaded += (_, _) => _march?.Stop();
        }

        if (_march is null)
        {
            _march = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(40)
            };
            _march.Tick += (_, _) =>
            {
                if (ArmedToolId.Length > 0 || Selection.Count == 0)
                {
                    _march.Stop();
                    _pageStroke?.InvalidateVisual();
                    return;
                }

                if (_pageStroke is null || _pageStroke.Visibility != Visibility.Visible)
                {
                    _march.Stop();
                    return;
                }

                _pageStroke.InvalidateVisual();
            };
        }

        if (!_march.IsEnabled)
            _march.Start();
    }

    private static bool TryStoredBox(GeometrySection section, out Rect rect)
    {
        rect = default;
        var points = section.Points;
        if (points.Count < 3)
            return false;

        var box = new GeometrySection();
        if (!WriteBox(box, points[0], points[2]))
            return false;

        if (points.Count != box.Points.Count || section.EdgeFlags.Count != box.EdgeFlags.Count)
            return false;

        for (var i = 0; i < box.Points.Count; i++)
        {
            if (points[i] != box.Points[i])
                return false;
        }

        var first = box.Points[0];
        var opposite = box.Points[2];
        rect = RectFromCorners(first.X, first.Y, opposite.X, opposite.Y);
        return true;
    }

    private void DrawArcEdge(
        DrawingContext drawingContext,
        Pen pen,
        GeometryPoint start,
        GeometryPoint through,
        GeometryPoint end)
    {
        if (start.X == end.X && start.Y == end.Y)
        {
            DrawFullCircle(drawingContext, pen, start, through);
            return;
        }

        if (!TryArcGeometry(start, through, end, out var geometry))
        {
            drawingContext.DrawLine(pen, new Point(start.X, start.Y), new Point(through.X, through.Y));
            drawingContext.DrawLine(pen, new Point(through.X, through.Y), new Point(end.X, end.Y));
            return;
        }

        drawingContext.DrawGeometry(null, pen, geometry);
    }

    private static bool DrawFullCircle(
        DrawingContext drawingContext,
        Pen pen,
        GeometryPoint start,
        GeometryPoint through)
    {
        if (!TryFullCircle(start, through, out var center, out var radius))
            return false;

        drawingContext.DrawEllipse(null, pen, center, radius, radius);
        return true;
    }

    private static bool TryFullCircle(
        GeometryPoint start,
        GeometryPoint through,
        out Point center,
        out double radius)
    {
        var dx = through.X - start.X;
        var dy = through.Y - start.Y;
        var diameter = Math.Sqrt((dx * dx) + (dy * dy));
        if (diameter <= 0 || !double.IsFinite(diameter))
        {
            center = default;
            radius = 0;
            return false;
        }

        radius = diameter / 2;
        center = new Point((start.X + through.X) / 2, (start.Y + through.Y) / 2);
        return true;
    }

    private static bool TryArcCircle(
        GeometryPoint start,
        GeometryPoint through,
        GeometryPoint end,
        out double centerX,
        out double centerY,
        out double radius,
        out double startAngle,
        out double sweep,
        out bool clockwise)
    {
        return GeometryLength.TryRead(
            start,
            through,
            end,
            out centerX,
            out centerY,
            out radius,
            out startAngle,
            out _,
            out sweep,
            out clockwise);
    }

    private static bool TryArcGeometry(
        GeometryPoint start,
        GeometryPoint through,
        GeometryPoint end,
        out PathGeometry geometry)
    {
        geometry = new PathGeometry();
        if (start.X == end.X && start.Y == end.Y)
            return false;

        if (!TryArcCircle(start, through, end, out _, out _, out var radius, out _, out var sweep, out var clockwise))
            return false;

        var figure = new PathFigure
        {
            StartPoint = new Point(start.X, start.Y),
            IsClosed = false,
            IsFilled = false
        };
        figure.Segments.Add(new ArcSegment
        {
            Point = new Point(end.X, end.Y),
            Size = new Size(radius, radius),
            SweepDirection = clockwise ? SweepDirection.Clockwise : SweepDirection.Counterclockwise,
            IsLargeArc = sweep > Math.PI
        });
        geometry.Figures.Add(figure);
        return true;
    }

    private static double PositiveTurn(double radians)
    {
        return GeometryLength.PositiveTurn(radians);
    }
}
