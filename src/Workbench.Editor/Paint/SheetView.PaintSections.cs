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
        BeginSnapCandidates();
        ClearLiveDragCache();
        var noteHover = BeginLiveHover(out var hoverPage, out var hoverScale);
        var plain = new Pen(Brushes.Black, 1);
        plain.Freeze();
        var chosen = new Pen(Brushes.Green, 1);
        chosen.Freeze();
        var march = ArmedToolId.Length == 0 && Selection.Count > 0;
        DashStyle? marching = null;
        if (march)
        {
            ReadCalibrateView(out var scale, out _, out _);
            marching = MarchingDash(scale);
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
                NoteSnapBox(box);
                if (noteHover)
                    NoteLiveHoverRect(hoverPage, hoverScale, box);
                continue;
            }

            var index = 1;
            while (index < section.Points.Count)
            {
                if (index + 1 < section.Points.Count && ArcEdgePair(section.EdgeFlags, index - 1))
                {
                    var arcStart = DragPoint(section, index - 1);
                    var arcThrough = DragPoint(section, index);
                    var arcEnd = DragPoint(section, index + 1);
                    DrawArcEdge(drawingContext, pen, arcStart, arcThrough, arcEnd);
                    if (noteHover)
                        NoteLiveHoverArc(hoverPage, hoverScale, arcStart, arcThrough, arcEnd);
                    index += 2;
                    continue;
                }

                var start = DragPoint(section, index - 1);
                var end = DragPoint(section, index);
                drawingContext.DrawLine(pen, new Point(start.X, start.Y), new Point(end.X, end.Y));
                NoteSnapVertex(start);
                NoteSnapVertex(end);
                NoteSnapEdge(start, end);
                if (noteHover)
                    NoteLiveHoverChord(hoverPage, hoverScale, start, end);
                index++;
            }
        }

        PaintHover(drawingContext);
        PaintSelectWindow(drawingContext);
        DriveMarch(march);
    }

    private static DashStyle MarchingDash(double scale)
    {
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        var dash = 8 / scale;
        var gap = 5 / scale;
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

        return Brushes.Green;
    }

    private bool RowCacheCovers()
    {
        if (!ReferenceEquals(_rowSections, Sections) || _rowBrush is null)
            return false;

        foreach (var section in Sections)
        {
            if (!_rowBrush.ContainsKey(section))
                return false;
        }

        return true;
    }

    private void LoadRowBrushes()
    {
        var brushes = new Dictionary<GeometrySection, Brush>();
        IReadOnlyList<GeometryInstance> instances = Array.Empty<GeometryInstance>();
        var store = JobGeometryStore();
        if (store is not null)
        {
            try
            {
                instances = store.LoadJob();
            }
            catch (Exception error) when (error is InvalidOperationException
                or IOException
                or ArgumentException
                or DbException)
            {
            }
        }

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

            brushes[section] = brush ?? Brushes.Green;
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

    private void NoteSnapBox(Rect box)
    {
        var points = BoxPoints(box);
        if (points is null)
            return;

        for (var i = 1; i < points.Count; i++)
        {
            NoteSnapVertex(points[i - 1]);
            NoteSnapEdge(points[i - 1], points[i]);
        }
    }

    private List<GeometryPoint>? BoxPoints(Rect box)
    {
        if (_openBox is GeometrySection open && GuideBoxMatches(open, box))
            return open.Points;

        var written = new GeometrySection();
        if (!WriteBox(written, new GeometryPoint(box.Left, box.Top), new GeometryPoint(box.Right, box.Bottom)))
            return null;

        return written.Points;
    }

    private static bool GuideBoxMatches(GeometrySection section, Rect box)
    {
        var points = section.Points;
        if (points.Count != 5)
            return false;

        var first = points[0];
        var opposite = points[2];
        return Math.Min(first.X, opposite.X) == box.Left
            && Math.Max(first.X, opposite.X) == box.Right
            && Math.Min(first.Y, opposite.Y) == box.Top
            && Math.Max(first.Y, opposite.Y) == box.Bottom;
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
        rect = new Rect(
            new Point(Math.Min(first.X, opposite.X), Math.Min(first.Y, opposite.Y)),
            new Point(Math.Max(first.X, opposite.X), Math.Max(first.Y, opposite.Y)));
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
            if (!DrawFullCircle(drawingContext, pen, start, through))
                return;

            NoteSnapVertex(start);
            NoteSnapArc(start, through, end);
            return;
        }

        if (!TryArcGeometry(start, through, end, out var geometry))
        {
            drawingContext.DrawLine(pen, new Point(start.X, start.Y), new Point(through.X, through.Y));
            drawingContext.DrawLine(pen, new Point(through.X, through.Y), new Point(end.X, end.Y));
            NoteSnapVertex(start);
            NoteSnapVertex(through);
            NoteSnapVertex(end);
            NoteSnapEdge(start, through);
            NoteSnapEdge(through, end);
            return;
        }

        drawingContext.DrawGeometry(null, pen, geometry);
        NoteSnapVertex(start);
        NoteSnapVertex(end);
        NoteSnapArc(start, through, end);
    }

    private static bool ArcEdgePair(IReadOnlyList<bool> flags, int edge)
    {
        return edge >= 0 && edge + 1 < flags.Count && flags[edge] && flags[edge + 1];
    }

    private static bool DrawFullCircle(
        DrawingContext drawingContext,
        Pen pen,
        GeometryPoint start,
        GeometryPoint through)
    {
        var dx = through.X - start.X;
        var dy = through.Y - start.Y;
        var diameter = Math.Sqrt((dx * dx) + (dy * dy));
        if (diameter <= 0 || !double.IsFinite(diameter))
            return false;

        var radius = diameter / 2;
        drawingContext.DrawEllipse(
            null,
            pen,
            new Point((start.X + through.X) / 2, (start.Y + through.Y) / 2),
            radius,
            radius);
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
        centerX = 0;
        centerY = 0;
        radius = 0;
        startAngle = 0;
        sweep = 0;
        clockwise = false;
        if (start.X == end.X && start.Y == end.Y)
        {
            var dx = through.X - start.X;
            var dy = through.Y - start.Y;
            var diameter = Math.Sqrt((dx * dx) + (dy * dy));
            if (diameter <= 0 || !double.IsFinite(diameter))
                return false;

            centerX = (start.X + through.X) / 2;
            centerY = (start.Y + through.Y) / 2;
            radius = diameter / 2;
            startAngle = Math.Atan2(start.Y - centerY, start.X - centerX);
            var throughTurn = PositiveTurn(Math.Atan2(through.Y - centerY, through.X - centerX) - startAngle);
            if (throughTurn == 0 || !double.IsFinite(throughTurn))
                return false;

            sweep = Math.PI * 2;
            clockwise = true;
            return true;
        }

        if (start.X == through.X && start.Y == through.Y)
            return false;

        if (through.X == end.X && through.Y == end.Y)
            return false;

        var d = 2 * ((start.X * (through.Y - end.Y))
            + (through.X * (end.Y - start.Y))
            + (end.X * (start.Y - through.Y)));
        if (!double.IsFinite(d) || Math.Abs(d) < 1e-6)
            return false;

        var startSq = (start.X * start.X) + (start.Y * start.Y);
        var throughSq = (through.X * through.X) + (through.Y * through.Y);
        var endSq = (end.X * end.X) + (end.Y * end.Y);
        centerX = ((startSq * (through.Y - end.Y))
            + (throughSq * (end.Y - start.Y))
            + (endSq * (start.Y - through.Y))) / d;
        centerY = ((startSq * (end.X - through.X))
            + (throughSq * (start.X - end.X))
            + (endSq * (through.X - start.X))) / d;
        var radiusX = start.X - centerX;
        var radiusY = start.Y - centerY;
        radius = Math.Sqrt((radiusX * radiusX) + (radiusY * radiusY));
        if (radius <= 0 || !double.IsFinite(radius) || !double.IsFinite(centerX) || !double.IsFinite(centerY))
            return false;

        startAngle = Math.Atan2(start.Y - centerY, start.X - centerX);
        var throughDelta = PositiveTurn(Math.Atan2(through.Y - centerY, through.X - centerX) - startAngle);
        var endDelta = PositiveTurn(Math.Atan2(end.Y - centerY, end.X - centerX) - startAngle);
        if (throughDelta == 0 || endDelta == 0)
            return false;

        if (throughDelta <= endDelta)
        {
            clockwise = true;
            sweep = endDelta;
        }
        else
        {
            clockwise = false;
            sweep = (Math.PI * 2) - endDelta;
        }

        return true;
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
        var turn = Math.PI * 2;
        var angle = radians % turn;
        if (angle < 0)
            angle += turn;

        return angle;
    }
}
