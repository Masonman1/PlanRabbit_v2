using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public GeometryPoint SnapWinner(double x, double y)
    {
        if (!VertexSnap)
            return new GeometryPoint(x, y);

        var candidates = SnapCandidates;
        if (candidates.Count == 0)
            return new GeometryPoint(x, y);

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

        return new GeometryPoint(x, y);
    }

    private bool TryWinnerVertex(
        double x,
        double y,
        IReadOnlyList<SnapCandidate> candidates,
        out GeometryPoint vertex)
    {
        vertex = default;
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        GeometryPoint? nearest = null;
        var nearestDistance = double.PositiveInfinity;
        foreach (var candidate in candidates)
        {
            if (candidate.Kind != SnapCandidateKind.Vertex)
                continue;

            NoteSnapVertex(x, y, scale, candidate.Start, ref nearest, ref nearestDistance);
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

        olderVertical = new GeometryPoint(first.X, second.Y);
        newerVertical = new GeometryPoint(second.X, first.Y);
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
            return false;

        var origin = Draft.Points[^1];
        var dx = x - origin.X;
        var dy = y - origin.Y;
        if (dx == 0 && dy == 0)
            return false;

        GeometryPoint? nearest = null;
        var nearestDistance = double.PositiveInfinity;
        foreach (var candidate in candidates)
        {
            if (candidate.Kind != SnapCandidateKind.Edge)
                continue;

            if (Draft.RubberBandEnd is GeometryPoint band
                && candidate.Start == origin
                && candidate.End == band)
                continue;

            if (TryRubberMeeting(origin, dx, dy, x, y, candidate.Start, candidate.End, out var hit))
                NoteMeeting(x, y, hit, ref nearest, ref nearestDistance);
        }

        if (nearest is not GeometryPoint found)
            return false;

        meeting = found;
        return true;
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

        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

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
            locked = new GeometryPoint(lineX, lineY);
            return true;
        }

        if (lockedX is double verticalX)
        {
            locked = new GeometryPoint(verticalX, y);
            return true;
        }

        if (lockedY is double horizontalY)
        {
            locked = new GeometryPoint(x, horizontalY);
            return true;
        }

        return false;
    }
}
