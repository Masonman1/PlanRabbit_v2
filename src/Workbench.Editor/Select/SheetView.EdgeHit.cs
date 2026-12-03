using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private int _nearestEdge = -1;

    private GeometryPoint _nearestEdgePoint;

    private bool _nearestEdgeArc;

    private GeometryPoint _nearestEdgeStart;

    private GeometryPoint _nearestEdgeThrough;

    private GeometryPoint _nearestEdgeEnd;

    private bool EdgeHit(double x, double y, out GeometrySection? section, out int edge, out GeometryPoint point)
    {
        section = null;
        edge = -1;
        point = default;
        if (HitDragVertex(x, y, out _, out _))
            return false;

        if (!TryNearestSection(x, y, out section) || section is null || _nearestEdge < 0)
            return false;

        edge = _nearestEdge;
        point = _nearestEdgePoint;
        return true;
    }

    private bool TryNearestSection(double x, double y, out GeometrySection? nearest)
    {
        nearest = null;
        _nearestEdge = -1;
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
                        Note(section, sweep * scale, step.Edge + offset, point, true, start, through, end);

                    continue;
                }

                var chordEnd = step.Edge + 1 < points.Count ? points[step.Edge + 1] : points[0];
                NoteChord(section, step.Edge, points[step.Edge], chordEnd);
            }
        }

        if (found is null || nearestDistance > SelectReach)
        {
            nearest = null;
            _nearestEdge = -1;
            _nearestEdgePoint = default;
            _nearestEdgeArc = false;
            _nearestEdgeStart = default;
            _nearestEdgeThrough = default;
            _nearestEdgeEnd = default;
            return false;
        }

        nearest = found;
        return true;

        void NoteChord(GeometrySection section, int edge, GeometryPoint start, GeometryPoint end)
        {
            DistanceToEdge(x, y, start, end, out var point);
            Note(section, ViewPixels(x, y, point.X, point.Y), edge, point, false, start, start, end);
        }

        void Note(
            GeometrySection section,
            double distance,
            int edge,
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
            _nearestEdge = edge;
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
