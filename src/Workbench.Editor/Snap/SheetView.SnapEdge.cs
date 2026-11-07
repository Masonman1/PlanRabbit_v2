using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double SnapEdgePixels = 8;
    private const double SnapEdgeVertexPixels = 10;

    public GeometryPoint? SnapEdge(double x, double y)
    {
        if (ArmedToolId != LinearToolId || !VertexSnap || EdgeVertexInRange(x, y))
            return null;

        GeometryPoint? nearest = null;
        var nearestDistance = double.PositiveInfinity;

        if (Draft.Points.Count >= 1)
            NoteRubberBand(x, y, Draft.Points[^1], ref nearest, ref nearestDistance);

        foreach (var vertex in Guidelines)
        {
            NoteVertical(x, y, vertex.X, ref nearest, ref nearestDistance);
            NoteHorizontal(x, y, vertex.Y, ref nearest, ref nearestDistance);
        }

        return nearest;
    }

    private bool EdgeVertexInRange(double x, double y)
    {
        foreach (var section in Sections)
        {
            foreach (var point in section.Points)
            {
                if (EdgeDistance(x, y, point.X, point.Y) <= SnapEdgeVertexPixels)
                    return true;
            }
        }

        return false;
    }

    private void NoteRubberBand(
        double x,
        double y,
        GeometryPoint origin,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        var dx = x - origin.X;
        var dy = y - origin.Y;
        if (dx == 0 && dy == 0)
            return;

        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            for (var i = 1; i < section.Points.Count; i++)
            {
                if (TryRubberMeeting(origin, dx, dy, x, y, section.Points[i - 1], section.Points[i], out var meeting))
                    NoteMeeting(x, y, meeting, ref nearest, ref nearestDistance);
            }
        }
    }

    private void NoteVertical(
        double x,
        double y,
        double lineX,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            for (var i = 1; i < section.Points.Count; i++)
            {
                if (TryVerticalMeeting(lineX, x, y, section.Points[i - 1], section.Points[i], out var meeting))
                    NoteMeeting(x, y, meeting, ref nearest, ref nearestDistance);
            }
        }
    }

    private void NoteHorizontal(
        double x,
        double y,
        double lineY,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            for (var i = 1; i < section.Points.Count; i++)
            {
                if (TryHorizontalMeeting(lineY, x, y, section.Points[i - 1], section.Points[i], out var meeting))
                    NoteMeeting(x, y, meeting, ref nearest, ref nearestDistance);
            }
        }
    }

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

        meeting = new GeometryPoint(start.X + (along * ex), start.Y + (along * ey));
        return true;
    }

    private static bool TryVerticalMeeting(
        double lineX,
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

        if (ex == 0)
        {
            if (start.X != lineX)
                return false;

            return TryClosestOnEdge(x, y, start, ex, ey, out meeting);
        }

        var along = (lineX - start.X) / ex;
        if (along < 0 || along > 1)
            return false;

        meeting = new GeometryPoint(lineX, start.Y + (along * ey));
        return true;
    }

    private static bool TryHorizontalMeeting(
        double lineY,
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

        if (ey == 0)
        {
            if (start.Y != lineY)
                return false;

            return TryClosestOnEdge(x, y, start, ex, ey, out meeting);
        }

        var along = (lineY - start.Y) / ey;
        if (along < 0 || along > 1)
            return false;

        meeting = new GeometryPoint(start.X + (along * ex), lineY);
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

        var along = ((x - start.X) * ex + (y - start.Y) * ey) / lengthSquared;
        if (along < 0)
            along = 0;
        else if (along > 1)
            along = 1;

        meeting = new GeometryPoint(start.X + (along * ex), start.Y + (along * ey));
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
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        var dx = otherX - x;
        var dy = otherY - y;
        var distance = Math.Sqrt((dx * dx) + (dy * dy)) * scale;
        if (!double.IsFinite(distance))
            return double.PositiveInfinity;

        return distance;
    }
}
