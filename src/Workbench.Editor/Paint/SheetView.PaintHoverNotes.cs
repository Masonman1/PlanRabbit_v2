using System.Windows;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _liveHoverOpen;

    private bool _liveHoverFound;

    private double _liveHoverDistance;

    private bool _liveHoverArc;

    private GeometryPoint _liveHoverStart;

    private GeometryPoint _liveHoverThrough;

    private GeometryPoint _liveHoverEnd;

    private void NotePaintedHover()
    {
        if (!BeginLiveHover(out var page, out var scale))
            return;

        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            if (TryLiveDragRect(section, out var box) || (!DraggingSectionPoint(section) && TryStoredBox(section, out box)))
            {
                NoteLiveHoverRect(page, box);
                continue;
            }

            foreach (var step in GeometryLength.Walk(section.Points, section.EdgeFlags))
            {
                if (step.Arc)
                {
                    NoteLiveHoverArc(
                        page,
                        scale,
                        DragPoint(section, step.Edge),
                        DragPoint(section, step.Edge + 1),
                        DragPoint(section, step.Edge + 2));
                    continue;
                }

                NoteLiveHoverChord(page, DragPoint(section, step.Edge), DragPoint(section, step.Edge + 1));
            }
        }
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
        scale = ViewScale();
        return true;
    }

    private void NoteLiveHoverRect(GeometryPoint page, Rect box)
    {
        var leftTop = new GeometryPoint(box.Left, box.Top);
        var rightTop = new GeometryPoint(box.Right, box.Top);
        var rightBottom = new GeometryPoint(box.Right, box.Bottom);
        var leftBottom = new GeometryPoint(box.Left, box.Bottom);
        NoteLiveHoverChord(page, leftTop, rightTop);
        NoteLiveHoverChord(page, rightTop, rightBottom);
        NoteLiveHoverChord(page, rightBottom, leftBottom);
        NoteLiveHoverChord(page, leftBottom, leftTop);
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
            NoteLiveHoverChord(page, start, through);
            NoteLiveHoverChord(page, through, end);
        }
    }

    private void NoteLiveHoverChord(GeometryPoint page, GeometryPoint start, GeometryPoint end)
    {
        DistanceToEdge(page.X, page.Y, start, end, out var point);
        NoteLiveHover(ViewPixels(page.X, page.Y, point.X, point.Y), false, start, start, end);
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

    private bool TryLiveDragHover(double scale, out int index, out double nearest)
    {
        index = -1;
        nearest = double.PositiveInfinity;
        if (_vertexDragSection is not GeometrySection section || !DraggingSectionPoint(section))
            return false;

        if (section.Points.Count < 2)
            return false;

        for (var i = 0; i < section.Points.Count; i++)
        {
            var distance = HoverDistance(DragPoint(section, i), scale);
            if (distance >= nearest)
                continue;

            nearest = distance;
            index = i;
        }

        return index >= 0;
    }

    private void TryHoveredStoredPoint(double scale, out GeometrySection? section, out int index, out double nearest)
    {
        section = null;
        index = -1;
        nearest = double.PositiveInfinity;
        if (!IsMouseOver)
            return;

        foreach (var candidate in Sections)
        {
            if (candidate.Points.Count < 2 || DraggingSectionPoint(candidate))
                continue;

            for (var i = 0; i < candidate.Points.Count; i++)
            {
                var distance = HoverDistance(candidate.Points[i], scale);
                if (distance >= nearest)
                    continue;

                nearest = distance;
                section = candidate;
                index = i;
            }
        }
    }

    private double HoverDistance(GeometryPoint point, double scale)
    {
        if (!IsMouseOver)
            return double.PositiveInfinity;

        var page = ViewToPage(Mouse.GetPosition(this));
        var dx = (point.X - page.X) * scale;
        var dy = (point.Y - page.Y) * scale;
        if (!double.IsFinite(dx) || !double.IsFinite(dy))
            return double.PositiveInfinity;

        if (Math.Abs(dx) > VertexSquareViewPixels / 2 || Math.Abs(dy) > VertexSquareViewPixels / 2)
            return double.PositiveInfinity;

        return (dx * dx) + (dy * dy);
    }
}
