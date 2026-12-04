using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public GeometryPoint SnapWinner(double x, double y)
    {
        if (!VertexSnap)
            return new GeometryPoint(0, 0, x, y);

        var candidates = SnapCandidates;
        if (candidates.Count == 0)
            return new GeometryPoint(0, 0, x, y);

        if (TryWinnerVertex(x, y, candidates, out var vertex))
            return vertex;

        if (TryWinnerCrossing(x, y, candidates, out var crossing))
            return crossing;

        if (TryWinnerEdge(x, y, candidates, out var edge))
            return edge;

        if (TryWinnerGuideline(x, y, candidates, out var band))
            return band;

        var ortho = Ortho(x, y);
        if (ortho.X != x || ortho.Y != y)
            return ortho;

        if (TryWinnerLock(x, y, candidates, out var locked)
            && DistanceToCrossing(x, y, locked) <= VertexSnapViewPixels)
            return locked;

        return new GeometryPoint(0, 0, x, y);
    }

    private bool TryWinnerVertex(
        double x,
        double y,
        IReadOnlyList<SnapCandidate> candidates,
        out GeometryPoint vertex)
    {
        vertex = default;
        GeometryPoint? nearest = null;
        var nearestDistance = double.PositiveInfinity;
        foreach (var candidate in candidates)
        {
            if (candidate.Kind != SnapCandidateKind.Vertex)
                continue;

            NoteSnapVertex(x, y, candidate.Start, ref nearest, ref nearestDistance);
        }

        if (nearest is not GeometryPoint found)
            return false;

        vertex = found;
        return true;
    }

    private bool TryGuidelineCrossings(
        IReadOnlyList<SnapCandidate> candidates,
        out GeometryPoint olderVertical,
        out GeometryPoint newerVertical)
    {
        olderVertical = default;
        newerVertical = default;
        GeometryPoint? older = null;
        GeometryPoint? newer = null;
        foreach (var candidate in candidates)
        {
            if (candidate.Kind != SnapCandidateKind.Guideline)
                continue;

            if (older is null)
                older = candidate.Start;
            else
            {
                newer = candidate.Start;
                break;
            }
        }

        if (older is not GeometryPoint first || newer is not GeometryPoint second)
            return false;

        olderVertical = new GeometryPoint(0, 0, first.X, second.Y);
        newerVertical = new GeometryPoint(0, 0, second.X, first.Y);
        return true;
    }

    private bool TryWinnerCrossing(
        double x,
        double y,
        IReadOnlyList<SnapCandidate> candidates,
        out GeometryPoint crossing)
    {
        crossing = default;
        if (!TryGuidelineCrossings(candidates, out var olderVertical, out var newerVertical))
            return false;

        var olderDistance = DistanceToCrossing(x, y, olderVertical);
        var newerDistance = DistanceToCrossing(x, y, newerVertical);
        var chosen = olderVertical;
        var distance = olderDistance;
        if (newerDistance < olderDistance)
        {
            chosen = newerVertical;
            distance = newerDistance;
        }

        if (distance > VertexSnapViewPixels)
            return false;

        crossing = chosen;
        return true;
    }

    private bool TryWinnerEdge(
        double x,
        double y,
        IReadOnlyList<SnapCandidate> candidates,
        out GeometryPoint meeting)
    {
        meeting = default;
        if (Draft.Points.Count < 1)
        {
            if (ArmedToolId != LinearToolId)
                return false;

            return TryWinnerNearestEdge(x, y, candidates, out meeting);
        }

        var origin = Draft.Points[^1];
        var dx = x - origin.X;
        var dy = y - origin.Y;
        if (dx == 0 && dy == 0)
            return false;

        GeometryPoint? nearest = null;
        var nearestDistance = double.PositiveInfinity;
        foreach (var candidate in candidates)
        {
            if (candidate.Kind == SnapCandidateKind.Edge)
            {
                if (Draft.RubberBandEnd is GeometryPoint band
                    && candidate.Start == origin
                    && candidate.End == band)
                    continue;

                if (TryRubberMeeting(origin, dx, dy, x, y, candidate.Start, candidate.End, out var hit))
                    NoteMeeting(x, y, hit, ref nearest, ref nearestDistance);
                continue;
            }

            if (candidate.Kind != SnapCandidateKind.Arc || LiveRubberArc(candidate))
                continue;

            NoteArcSweep(
                origin,
                dx,
                dy,
                x,
                y,
                candidate.Start,
                candidate.Through,
                candidate.End,
                ref nearest,
                ref nearestDistance);
        }

        if (nearest is not GeometryPoint found)
            return false;

        meeting = found;
        return true;
    }

    private bool TryWinnerNearestEdge(
        double x,
        double y,
        IReadOnlyList<SnapCandidate> candidates,
        out GeometryPoint meeting)
    {
        meeting = default;
        GeometryPoint? nearest = null;
        var nearestDistance = double.PositiveInfinity;
        foreach (var candidate in candidates)
        {
            if (candidate.Kind == SnapCandidateKind.Edge)
            {
                var ex = candidate.End.X - candidate.Start.X;
                var ey = candidate.End.Y - candidate.Start.Y;
                if (!TryClosestOnEdge(x, y, candidate.Start, ex, ey, out var hit))
                    continue;

                NoteMeeting(x, y, hit, ref nearest, ref nearestDistance);
                continue;
            }

            if (candidate.Kind != SnapCandidateKind.Arc)
                continue;

            if (!GeometryLength.TrySweep(
                    x,
                    y,
                    candidate.Start,
                    candidate.Through,
                    candidate.End,
                    out var arcHit,
                    out _,
                    out _,
                    out _))
                continue;

            NoteMeeting(x, y, arcHit, ref nearest, ref nearestDistance);
        }

        if (nearest is not GeometryPoint found)
            return false;

        meeting = found;
        return true;
    }

    private bool LiveRubberArc(SnapCandidate candidate)
    {
        if (_arcPhase != ArcEndPhase || Draft.RubberBandEnd is not GeometryPoint band)
            return false;

        var liveThrough = Draft.Points.Count - 1;
        if (_arcStartIndex < 0 || _arcStartIndex >= liveThrough)
            return false;

        var arcStart = Draft.Points[_arcStartIndex];
        var through = Draft.Points[liveThrough];
        var arcEnd = ArcEndHitsStart(band.X, band.Y) ? arcStart : band;
        return candidate.Start == arcStart
            && candidate.Through == through
            && candidate.End == arcEnd;
    }

    private void NoteArcSweep(
        GeometryPoint origin,
        double dx,
        double dy,
        double x,
        double y,
        GeometryPoint start,
        GeometryPoint through,
        GeometryPoint end,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        if (!TryArcCircle(start, through, end, out var centerX, out var centerY, out var radius, out var startAngle, out var sweep, out var clockwise))
            return;

        var fx = origin.X - centerX;
        var fy = origin.Y - centerY;
        var a = (dx * dx) + (dy * dy);
        if (a == 0 || !double.IsFinite(a))
            return;

        var b = 2 * ((fx * dx) + (fy * dy));
        var c = ((fx * fx) + (fy * fy)) - (radius * radius);
        var discriminant = (b * b) - (4 * a * c);
        if (!double.IsFinite(discriminant) || discriminant < 0)
            return;

        var root = Math.Sqrt(discriminant);
        NoteArcHit(origin, dx, dy, x, y, (-b - root) / (2 * a), centerX, centerY, startAngle, sweep, clockwise, ref nearest, ref nearestDistance);
        if (root == 0)
            return;

        NoteArcHit(origin, dx, dy, x, y, (-b + root) / (2 * a), centerX, centerY, startAngle, sweep, clockwise, ref nearest, ref nearestDistance);
    }

    private void NoteArcHit(
        GeometryPoint origin,
        double dx,
        double dy,
        double x,
        double y,
        double t,
        double centerX,
        double centerY,
        double startAngle,
        double sweep,
        bool clockwise,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        if (!double.IsFinite(t))
            return;

        var hit = new GeometryPoint(0, 0, origin.X + (t * dx), origin.Y + (t * dy));
        if (!OnArcSweep(hit, centerX, centerY, startAngle, sweep, clockwise))
            return;

        NoteMeeting(x, y, hit, ref nearest, ref nearestDistance);
    }

    private static bool OnArcSweep(
        GeometryPoint hit,
        double centerX,
        double centerY,
        double startAngle,
        double sweep,
        bool clockwise)
    {
        var turn = PositiveTurn(Math.Atan2(hit.Y - centerY, hit.X - centerX) - startAngle);
        return GeometryLength.TryParam(turn, sweep, clockwise, out _);
    }

    private bool TryWinnerGuideline(
        double x,
        double y,
        IReadOnlyList<SnapCandidate> candidates,
        out GeometryPoint meeting)
    {
        meeting = default;
        if (_circleClosed || _arcPhase != 0 || DraftKind == BoxKind || Draft.Points.Count < 1)
            return false;

        var origin = Draft.Points[^1];
        var aim = Ortho(x, y);
        var dx = aim.X - origin.X;
        var dy = aim.Y - origin.Y;
        if (dx == 0 && dy == 0)
            return false;

        GeometryPoint? nearest = null;
        var nearestDistance = double.PositiveInfinity;
        foreach (var candidate in candidates)
        {
            if (candidate.Kind != SnapCandidateKind.Guideline)
                continue;

            NoteBandAxis(x, y, origin, dx, dy, candidate.Start.X, true, ref nearest, ref nearestDistance);
            NoteBandAxis(x, y, origin, dx, dy, candidate.Start.Y, false, ref nearest, ref nearestDistance);
        }

        if (nearest is not GeometryPoint found)
            return false;

        meeting = found;
        return true;
    }

    private bool TryWinnerLock(
        double x,
        double y,
        IReadOnlyList<SnapCandidate> candidates,
        out GeometryPoint locked)
    {
        locked = default;
        if (ArmedToolId != LinearToolId)
            return false;

        var scale = ViewScale();

        double? lockedX = null;
        var lockedXDistance = double.PositiveInfinity;
        double? lockedY = null;
        var lockedYDistance = double.PositiveInfinity;
        foreach (var candidate in candidates)
        {
            if (candidate.Kind != SnapCandidateKind.Guideline)
                continue;

            var verticalDistance = Math.Abs(candidate.Start.X - x) * scale;
            if (verticalDistance <= VertexSnapViewPixels && verticalDistance < lockedXDistance)
            {
                lockedXDistance = verticalDistance;
                lockedX = candidate.Start.X;
            }

            var horizontalDistance = Math.Abs(candidate.Start.Y - y) * scale;
            if (horizontalDistance <= VertexSnapViewPixels && horizontalDistance < lockedYDistance)
            {
                lockedYDistance = horizontalDistance;
                lockedY = candidate.Start.Y;
            }
        }

        if (lockedX is double lineX && lockedY is double lineY)
        {
            locked = new GeometryPoint(0, 0, lineX, lineY);
            return true;
        }

        if (lockedX is double verticalX)
        {
            locked = new GeometryPoint(0, 0, verticalX, y);
            return true;
        }

        if (lockedY is double horizontalY)
        {
            locked = new GeometryPoint(0, 0, x, horizontalY);
            return true;
        }

        return false;
    }
}
