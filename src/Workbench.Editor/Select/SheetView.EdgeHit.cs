using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _nearestEdgeHit;

    private GeometryEdgeFlag _nearestEdge;

    private GeometryPoint _nearestEdgeVertex;

    private GeometryPoint _nearestEdgePoint;

    private bool _nearestEdgeArc;

    private GeometryPoint _nearestEdgeStart;

    private GeometryPoint _nearestEdgeThrough;

    private GeometryPoint _nearestEdgeEnd;

    private bool EdgeHit(double x, double y, out GeometrySection? section, out GeometryPoint edgePoint, out GeometryPoint point)
    {
        section = null;
        edgePoint = default;
        point = default;
        if (HitDragVertex(x, y, out _, out _))
            return false;

        if (!TryNearestSection(x, y, out section) || section is null || !_nearestEdgeHit)
            return false;

        edgePoint = _nearestEdgeVertex;
        point = _nearestEdgePoint;
        return true;
    }

    private bool TryNearestSection(double x, double y, out GeometrySection? nearest)
    {
        nearest = null;
        _nearestEdgeHit = false;
        _nearestEdge = default;
        _nearestEdgeVertex = default;
        _nearestEdgePoint = default;
        _nearestEdgeArc = false;
        _nearestEdgeStart = default;
        _nearestEdgeThrough = default;
        _nearestEdgeEnd = default;
        GeometrySection? found = null;
        var nearestDistance = double.PositiveInfinity;
        var scale = ViewScale();

        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            var points = section.Points;
            foreach (var step in GeometryLength.Walk(points, section.EdgeFlags, section.Closed))
            {
                if (step.Arc)
                {
                    var start = points[step.Edge];
                    var through = points[step.Edge + 1];
                    var end = points[step.Edge + 2];
                    if (GeometryLength.TrySweep(x, y, start, through, end, out var point, out var offset, out _, out var sweep))
                        Note(section, sweep * scale, points[step.Edge + offset], point, true, start, through, end);

                    continue;
                }

                var chordEnd = step.Edge + 1 < points.Count ? points[step.Edge + 1] : points[0];
                NoteChord(section, points[step.Edge], chordEnd);
            }
        }

        if (found is null || nearestDistance > SelectReach)
        {
            nearest = null;
            _nearestEdgeHit = false;
            _nearestEdge = default;
            _nearestEdgeVertex = default;
            _nearestEdgePoint = default;
            _nearestEdgeArc = false;
            _nearestEdgeStart = default;
            _nearestEdgeThrough = default;
            _nearestEdgeEnd = default;
            return false;
        }

        nearest = found;
        return true;

        void NoteChord(GeometrySection section, GeometryPoint start, GeometryPoint end)
        {
            DistanceToEdge(x, y, start, end, out var point);
            Note(section, ViewPixels(x, y, point.X, point.Y), start, point, false, start, start, end);
        }

        void Note(
            GeometrySection section,
            double distance,
            GeometryPoint edgeVertex,
            GeometryPoint point,
            bool arc,
            GeometryPoint start,
            GeometryPoint through,
            GeometryPoint end)
        {
            if (!double.IsFinite(distance) || distance >= nearestDistance)
                return;

            nearestDistance = distance;
            found = section;
            _nearestEdgeHit = true;
            _nearestEdgeVertex = edgeVertex;
            _nearestEdge = GeometryLength.TryFlag(section.EdgeFlags, edgeVertex.Ordinal, out var flag)
                ? flag
                : default;
            _nearestEdgePoint = point;
            _nearestEdgeArc = arc;
            _nearestEdgeStart = start;
            _nearestEdgeThrough = through;
            _nearestEdgeEnd = end;
        }
    }

    private static double DistanceToEdge(
        double x,
        double y,
        GeometryPoint start,
        GeometryPoint end,
        out GeometryPoint point)
    {
        point = ClosestOnEdge(x, y, start, end.X - start.X, end.Y - start.Y);
        var ex = x - point.X;
        var ey = y - point.Y;
        return Math.Sqrt((ex * ex) + (ey * ey));
    }
}
