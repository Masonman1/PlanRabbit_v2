using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Workbench.Domain;

namespace Workbench.Editor;

public sealed class GeometryPaste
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

    public List<GeometrySection> Place(GeometryPoint pointer, string pageId)
    {
        Translate(pointer, out var dx, out var dy);
        var placed = new List<GeometrySection>();
        foreach (var section in Sections)
        {
            var copy = new GeometrySection
            {
                PageId = pageId ?? ""
            };
            foreach (var point in section.Points)
                copy.Points.Add(new GeometryPoint(point.X + dx, point.Y + dy));
            foreach (var flag in section.EdgeFlags)
                copy.EdgeFlags.Add(flag);

            placed.Add(copy);
        }

        return placed;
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
            Length = section.Length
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

        _paste.Translate(pointer, out var dx, out var dy);
        var geometry = new PathGeometry();
        foreach (var section in _paste.Sections)
        {
            if (section.Points.Count < 2)
                continue;

            var start = section.Points[0];
            var figure = new PathFigure
            {
                StartPoint = PastePageToView(start.X + dx, start.Y + dy),
                IsClosed = false,
                IsFilled = false
            };
            for (var i = 1; i < section.Points.Count; i++)
            {
                var point = section.Points[i];
                figure.Segments.Add(new LineSegment(PastePageToView(point.X + dx, point.Y + dy), true));
            }

            geometry.Figures.Add(figure);
        }

        _pasteGhost.Data = geometry;
        _pasteGhost.Visibility = Visibility.Visible;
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
