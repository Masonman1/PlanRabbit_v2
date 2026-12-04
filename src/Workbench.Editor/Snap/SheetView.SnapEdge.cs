using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double SnapEdgePixels = 8;

    private static bool TryRubberMeeting(
        GeometryPoint origin,
        double dx,
        double dy,
        double x,
        double y,
        GeometryPoint start,
        GeometryPoint end,
        out GeometryPoint meeting)
    {
        meeting = default;
        var ex = end.X - start.X;
        var ey = end.Y - start.Y;
        if (ex == 0 && ey == 0)
            return false;

        var denom = (dx * ey) - (dy * ex);
        var rx = start.X - origin.X;
        var ry = start.Y - origin.Y;
        if (denom == 0)
        {
            if ((rx * dy) - (ry * dx) != 0)
                return false;

            return TryClosestOnEdge(x, y, start, ex, ey, out meeting);
        }

        var along = ((rx * dy) - (ry * dx)) / denom;
        if (along < 0 || along > 1)
            return false;

        meeting = new GeometryPoint(0, 0, start.X + (along * ex), start.Y + (along * ey));
        return true;
    }

    private static bool TryClosestOnEdge(
        double x,
        double y,
        GeometryPoint start,
        double ex,
        double ey,
        out GeometryPoint meeting)
    {
        meeting = default;
        var lengthSquared = (ex * ex) + (ey * ey);
        if (lengthSquared == 0)
            return false;

        meeting = ClosestOnEdge(x, y, start, ex, ey);
        return true;
    }

    private void NoteMeeting(
        double x,
        double y,
        GeometryPoint candidate,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        var distance = EdgeDistance(x, y, candidate.X, candidate.Y);
        if (!double.IsFinite(distance) || distance > SnapEdgePixels)
            return;

        if (nearest is not null && distance >= nearestDistance)
            return;

        nearest = candidate;
        nearestDistance = distance;
    }

    private double EdgeDistance(double x, double y, double otherX, double otherY)
    {
        return ViewPixels(x, y, otherX, otherY);
    }
}
