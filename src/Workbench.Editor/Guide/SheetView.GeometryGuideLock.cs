using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double GuideLockPixels = 8;

    public GeometryPoint GeometryGuideLock(double x, double y)
    {
        if (ArmedToolId != LinearToolId || !VertexSnap || Guidelines.Count == 0)
            return new GeometryPoint(x, y);

        if (TryBandGuideline(x, y, out var meeting))
            return meeting;

        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        double? lockedX = null;
        var lockedXDistance = double.PositiveInfinity;
        double? lockedY = null;
        var lockedYDistance = double.PositiveInfinity;

        foreach (var vertex in Guidelines)
        {
            var verticalDistance = Math.Abs(vertex.X - x) * scale;
            if (verticalDistance <= GuideLockPixels && verticalDistance < lockedXDistance)
            {
                lockedXDistance = verticalDistance;
                lockedX = vertex.X;
            }

            var horizontalDistance = Math.Abs(vertex.Y - y) * scale;
            if (horizontalDistance <= GuideLockPixels && horizontalDistance < lockedYDistance)
            {
                lockedYDistance = horizontalDistance;
                lockedY = vertex.Y;
            }
        }

        if (lockedX is double lineX && lockedY is double lineY)
            return new GeometryPoint(lineX, lineY);

        if (lockedX is double verticalX)
            return new GeometryPoint(verticalX, y);

        if (lockedY is double horizontalY)
            return new GeometryPoint(x, horizontalY);

        return new GeometryPoint(x, y);
    }

    private bool TryBandGuideline(double x, double y, out GeometryPoint meeting)
    {
        meeting = default;
        if (_circleClosed || _arcPhase != 0 || DraftKind == BoxKind || Draft.Points.Count < 1)
            return false;

        if (VertexInsideSnapRange(x, y))
            return false;

        var origin = Draft.Points[^1];
        var dx = x - origin.X;
        var dy = y - origin.Y;
        if (dx == 0 && dy == 0)
            return false;

        GeometryPoint? nearest = null;
        var nearestDistance = double.PositiveInfinity;
        foreach (var vertex in Guidelines)
        {
            NoteBandAxis(x, y, origin, dx, dy, vertex.X, true, ref nearest, ref nearestDistance);
            NoteBandAxis(x, y, origin, dx, dy, vertex.Y, false, ref nearest, ref nearestDistance);
        }

        if (nearest is not GeometryPoint found)
            return false;

        meeting = found;
        return true;
    }

    private void NoteBandAxis(
        double x,
        double y,
        GeometryPoint origin,
        double dx,
        double dy,
        double line,
        bool vertical,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        var delta = vertical ? dx : dy;
        if (delta == 0)
            return;

        var along = vertical ? origin.X : origin.Y;
        var t = (line - along) / delta;
        if (t < 0 || !double.IsFinite(t))
            return;

        var meeting = vertical
            ? new GeometryPoint(line, origin.Y + (t * dy))
            : new GeometryPoint(origin.X + (t * dx), line);
        if (!double.IsFinite(meeting.X) || !double.IsFinite(meeting.Y))
            return;

        var distance = DistanceToCrossing(x, y, meeting);
        if (distance > GuideLockPixels || distance >= nearestDistance)
            return;

        nearestDistance = distance;
        nearest = meeting;
    }
}
