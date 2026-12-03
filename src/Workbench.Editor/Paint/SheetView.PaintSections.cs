using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private DispatcherTimer? _march;

    private bool _marchHooked;

    private IReadOnlyList<GeometrySection>? _rowSections;

    private Dictionary<GeometrySection, Brush>? _rowBrush;

    private HashSet<GeometrySection>? _rowColored;

    private HashSet<GeometrySection>? _rowHidden;

    public void RepaintSections()
    {
        RefreshLineWidth();
        _rowSections = null;
        _rowBrush = null;
        _rowColored = null;
        _rowHidden = null;
        _pageStroke?.InvalidateVisual();
    }

    public void PaintSections(DrawingContext drawingContext)
    {
        SectionInk(out var plain, out var band);
        foreach (var section in Sections)
        {
            if (LiveOwns(section))
                continue;

            PaintSectionBody(drawingContext, section, plain, band);
        }
    }

    private void PaintLiveSection(DrawingContext drawingContext)
    {
        if (!_vertexDragActive || _vertexDragSection is not GeometrySection section)
            return;

        SectionInk(out var plain, out var band);
        PaintSectionBody(drawingContext, section, plain, band);
    }

    private void PaintMarchingAnts(DrawingContext drawingContext)
    {
        if (Selection.Count == 0)
            return;

        var scale = ViewScale();
        var antWidth = 1 / scale;
        var ants = new Pen(Brushes.White, antWidth)
        {
            DashStyle = MarchingDash(scale, antWidth)
        };
        ants.Freeze();
        foreach (var section in Sections)
        {
            if (section.Points.Count < 2 || !Selection.Contains(section) || InstanceHidden(section))
                continue;

            DrawSection(drawingContext, section, ants);
        }
    }

    private void SectionInk(out Pen plain, out Pen? band)
    {
        var scale = ViewScale();
        var width = _lineWidth / scale;
        plain = new Pen(Brushes.Black, width);
        plain.Freeze();
        band = null;
        if (Selection.Count == 0)
            return;

        var red = new SolidColorBrush(Color.FromRgb(0xFF, 0x00, 0x00));
        red.Freeze();
        band = new Pen(red, 3 / scale);
        band.Freeze();
    }

    private void PaintSectionBody(DrawingContext drawingContext, GeometrySection section, Pen plain, Pen? band)
    {
        if (section.Points.Count < 2 || InstanceHidden(section))
            return;

        var ink = InstanceColor(section);
        DrawSection(drawingContext, section, ink is null ? plain : InkPen(ink, plain.Thickness));
        if (band is not null && Selection.Contains(section))
            DrawSection(drawingContext, section, band);
    }

    private void DrawSection(DrawingContext drawingContext, GeometrySection section, Pen pen)
    {
        var points = section.Points;
        foreach (var step in GeometryLength.Walk(points, section.EdgeFlags, section.Closed))
        {
            if (step.Arc)
            {
                var arcStart = DragPoint(section, step.Edge);
                var arcThrough = DragPoint(section, step.Edge + 1);
                var arcEnd = DragPoint(section, step.Edge + 2);
                DrawArcEdge(drawingContext, pen, arcStart, arcThrough, arcEnd);
                continue;
            }

            var endIndex = step.Edge + 1 < points.Count ? step.Edge + 1 : 0;
            var start = DragPoint(section, step.Edge);
            var end = DragPoint(section, endIndex);
            drawingContext.DrawLine(pen, new Point(start.X, start.Y), new Point(end.X, end.Y));
        }
    }

    private static DashStyle MarchingDash(double scale, double thickness)
    {
        var dash = DashOn / scale / thickness;
        var gap = DashOff / scale / thickness;
        var period = dash + gap;
        var offset = (Environment.TickCount64 / 1000.0) * (48 / scale / thickness) % period;
        if (offset < 0)
            offset += period;

        var style = new DashStyle(new DoubleCollection { dash, gap }, offset);
        style.Freeze();
        return style;
    }

    private static Pen InkPen(Brush brush, double width)
    {
        var pen = new Pen(brush, width);
        pen.Freeze();
        return pen;
    }

    private bool InstanceHidden(GeometrySection section)
    {
        if (!RowCacheCovers())
            LoadRowBrushes();

        return _rowHidden is not null && _rowHidden.Contains(section);
    }

    private Brush? InstanceColor(GeometrySection section)
    {
        if (!RowCacheCovers())
            LoadRowBrushes();

        if (_rowColored is null || !_rowColored.Contains(section))
            return null;

        if (_rowBrush is not null && _rowBrush.TryGetValue(section, out var brush))
            return brush;

        return null;
    }

    private bool RowCacheCovers()
    {
        return ReferenceEquals(_rowSections, Sections)
            && _rowBrush is not null
            && _rowColored is not null
            && _rowHidden is not null;
    }

    private void LoadRowBrushes()
    {
        var store = JobGeometryStore(_folder);
        if (store is null)
        {
            ClearRowInk();
            return;
        }

        IReadOnlyList<GeometryInstance> instances;
        IReadOnlyList<(string InstanceId, string PageId, bool Visible)> pages;
        try
        {
            instances = store.LoadJob();
            pages = store.ReadPageVisible();
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            ClearRowInk();
            return;
        }

        var pageVisible = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var row in pages)
            pageVisible[row.InstanceId + "\n" + row.PageId] = row.Visible;

        var brushes = new Dictionary<GeometrySection, Brush>();
        var colored = new HashSet<GeometrySection>();
        var hidden = new HashSet<GeometrySection>();
        var colors = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var section in Sections)
        {
            GeometryInstance? owner = null;
            foreach (var instance in instances)
            {
                foreach (var stored in instance.Sections)
                {
                    if (!SameStoredSection(stored, section))
                        continue;

                    owner = instance;
                    break;
                }

                if (owner is not null)
                    break;
            }

            if (owner is null)
                continue;

            if (pageVisible.TryGetValue(owner.Id + "\n" + section.PageId, out var visible) && !visible)
                hidden.Add(section);

            if (!colors.TryGetValue(owner.Id, out var color))
            {
                color = store.ReadBagValue(owner.Id, AppCatalog.ScaffoldColor);
                colors[owner.Id] = color;
            }

            if (string.IsNullOrWhiteSpace(color))
                continue;

            brushes[section] = ListRowFormat.Swatch(color);
            colored.Add(section);
        }

        _rowSections = Sections;
        _rowBrush = brushes;
        _rowColored = colored;
        _rowHidden = hidden;
    }

    private void ClearRowInk()
    {
        _rowSections = null;
        _rowBrush = null;
        _rowColored = null;
        _rowHidden = null;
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
                if (Selection.Count == 0)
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
            return;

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
