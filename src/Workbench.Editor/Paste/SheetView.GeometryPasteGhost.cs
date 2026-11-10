using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Workbench.Domain;

namespace Workbench.Editor;

public sealed partial class GeometryPaste
{
    private GeometryPaste(GeometryInstance source, List<GeometrySection> sections, bool sameInstance)
    {
        Source = source;
        Sections = sections;
        SameInstance = sameInstance;
    }

    public GeometryInstance Source { get; }

    public IReadOnlyList<GeometrySection> Sections { get; }

    public bool SameInstance { get; }

    public int Corner { get; private set; }

    public bool Armed { get; private set; } = true;

    public static GeometryPaste? Capture(
        GeometryInstance source,
        IReadOnlyList<GeometrySection> sections,
        bool sameInstance)
    {
        if (source is null || string.IsNullOrEmpty(source.Id) || sections is null || sections.Count == 0)
            return null;

        var header = new GeometryInstance
        {
            Id = source.Id,
            ToolId = source.ToolId,
            Name = source.Name,
            Color = source.Color,
            Type = source.Type
        };
        if (source.Bag is not null)
            GeometryBagCopy.Copy(source.Bag, header);

        var copies = new List<GeometrySection>();
        foreach (var section in sections)
            copies.Add(Clone(section));

        if (copies.Count == 0)
            return null;

        return new GeometryPaste(header, copies, sameInstance);
    }

    public void CycleCorner()
    {
        Corner = (Corner + 1) % 4;
    }

    public void Drop()
    {
        Armed = false;
    }

    public void Translate(GeometryPoint pointer, out double dx, out double dy)
    {
        var anchor = Anchor();
        dx = pointer.X - anchor.X;
        dy = pointer.Y - anchor.Y;
    }

    private GeometryPoint Anchor()
    {
        var has = false;
        var minX = 0.0;
        var minY = 0.0;
        var maxX = 0.0;
        var maxY = 0.0;
        foreach (var section in Sections)
        {
            foreach (var point in section.Points)
            {
                if (!has)
                {
                    minX = maxX = point.X;
                    minY = maxY = point.Y;
                    has = true;
                    continue;
                }

                if (point.X < minX)
                    minX = point.X;
                if (point.Y < minY)
                    minY = point.Y;
                if (point.X > maxX)
                    maxX = point.X;
                if (point.Y > maxY)
                    maxY = point.Y;
            }
        }

        if (!has)
            return new GeometryPoint(0, 0);

        return Corner switch
        {
            1 => new GeometryPoint(maxX, minY),
            2 => new GeometryPoint(maxX, maxY),
            3 => new GeometryPoint(minX, maxY),
            _ => new GeometryPoint(minX, minY)
        };
    }

    private static GeometrySection Clone(GeometrySection section)
    {
        var copy = new GeometrySection
        {
            PageId = section.PageId,
            Length = section.Length,
            Closed = section.Closed
        };
        foreach (var point in section.Points)
            copy.Points.Add(point);
        foreach (var flag in section.EdgeFlags)
            copy.EdgeFlags.Add(flag);

        return copy;
    }
}

public partial class SheetView
{
    private bool _pasteTracking;

    private GeometryPaste? _paste;

    private GeometryPoint? _pastePointer;

    private Path? _pasteGhost;

    public void GeometryPasteGhost(GeometryPoint pointer)
    {
        if (!double.IsFinite(pointer.X) || !double.IsFinite(pointer.Y))
            return;

        _pastePointer = pointer;
        ShowPasteGhost();
    }

    public void ShowPasteGhost()
    {
        if (_paste is not { Armed: true } || _pastePointer is not GeometryPoint pointer)
        {
            if (_pasteGhost is not null)
                _pasteGhost.Visibility = Visibility.Collapsed;

            return;
        }

        if (Content is not Grid grid)
            return;

        if (_pasteGhost is null)
        {
            _pasteGhost = new Path
            {
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                Fill = Brushes.Transparent,
                IsHitTestVisible = false,
                SnapsToDevicePixels = true,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
            Panel.SetZIndex(_pasteGhost, 2);
            grid.Children.Add(_pasteGhost);
        }

        _pasteGhost.Data = PasteGhostGeometry(pointer);
        _pasteGhost.Visibility = Visibility.Visible;
    }

    private Geometry PasteGhostGeometry(GeometryPoint pointer)
    {
        var paste = _paste;
        if (paste is null)
            return new PathGeometry();

        paste.Translate(pointer, out var dx, out var dy);
        var geometry = new PathGeometry();
        var ellipses = new List<EllipseGeometry>();
        foreach (var section in paste.Sections)
            AppendPasteSection(geometry, ellipses, section, dx, dy);

        if (ellipses.Count == 0)
            return geometry;

        var group = new GeometryGroup();
        group.Children.Add(geometry);
        foreach (var ellipse in ellipses)
            group.Children.Add(ellipse);
        return group;
    }

    private void AppendPasteSection(
        PathGeometry geometry,
        List<EllipseGeometry> ellipses,
        GeometrySection section,
        double dx,
        double dy)
    {
        var points = section.Points;
        if (points.Count < 2)
            return;

        PathFigure? figure = null;
        foreach (var step in GeometryLength.Walk(points, section.EdgeFlags, section.Closed))
        {
            if (step.Arc)
            {
                figure = null;
                var start = PasteGhostPoint(points[step.Edge], dx, dy);
                var through = PasteGhostPoint(points[step.Edge + 1], dx, dy);
                var end = PasteGhostPoint(points[step.Edge + 2], dx, dy);
                if (start.X == end.X && start.Y == end.Y)
                {
                    if (TryFullCircle(start, through, out var center, out var radius))
                        ellipses.Add(new EllipseGeometry(center, radius, radius));
                    continue;
                }

                if (TryArcGeometry(start, through, end, out var arc))
                {
                    foreach (var arcFigure in arc.Figures)
                    {
                        var copy = new PathFigure { StartPoint = arcFigure.StartPoint };
                        foreach (var segment in arcFigure.Segments)
                            copy.Segments.Add((PathSegment)segment.Clone());
                        geometry.Figures.Add(copy);
                    }

                    continue;
                }

                AppendPasteLine(geometry, ref figure, start, through);
                AppendPasteLine(geometry, ref figure, through, end);
                continue;
            }

            var lineStart = PasteGhostPoint(points[step.Edge], dx, dy);
            var endIndex = step.Edge + 1 < points.Count ? step.Edge + 1 : 0;
            AppendPasteLine(geometry, ref figure, lineStart, PasteGhostPoint(points[endIndex], dx, dy));
        }
    }

    private static void AppendPasteLine(
        PathGeometry geometry,
        ref PathFigure? figure,
        GeometryPoint start,
        GeometryPoint end)
    {
        if (figure is null)
        {
            figure = new PathFigure
            {
                StartPoint = new Point(start.X, start.Y)
            };
            geometry.Figures.Add(figure);
        }

        figure.Segments.Add(new LineSegment(new Point(end.X, end.Y), true));
    }

    private GeometryPoint PasteGhostPoint(GeometryPoint point, double dx, double dy)
    {
        var view = PastePageToView(point.X + dx, point.Y + dy);
        return new GeometryPoint(view.X, view.Y);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        EnsurePasteTracking();
        if (Window.GetWindow(this) is Window window)
            EnsurePastePageWatch(window);

        OnPasteGhostMove(this, e);
    }

    private void EnsurePasteTracking()
    {
        if (_pasteTracking)
            return;

        _pasteTracking = true;
        AddHandler(PreviewMouseMoveEvent, new MouseEventHandler(OnPasteGhostMove), true);
        AddHandler(PreviewMouseWheelEvent, new MouseWheelEventHandler(OnPasteGhostWheel), true);
    }

    private void OnPasteGhostMove(object sender, MouseEventArgs e)
    {
        GeometryPasteGhost(ViewToPage(e.GetPosition(this)));
        var pageId = PasteTargetPage();
        if (!string.Equals(pageId, _pasteOpenPage, StringComparison.Ordinal))
            GeometryPastePage(pageId);
    }

    private void OnPasteGhostWheel(object sender, MouseWheelEventArgs e)
    {
        ShowPasteGhost();
    }

    private Point PastePageToView(double x, double y)
    {
        if (_pageImage?.RenderTransform is Transform transform)
        {
            var view = transform.Transform(new Point(x, y));
            if (double.IsFinite(view.X) && double.IsFinite(view.Y))
                return view;
        }

        ReadCalibrateView(out var scale, out var offsetX, out var offsetY);
        return new Point((x * scale) + offsetX, (y * scale) + offsetY);
    }
}
