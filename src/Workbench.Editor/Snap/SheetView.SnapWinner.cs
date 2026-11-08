using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public GeometryPoint SnapWinner(double x, double y)
    {
        if (!VertexSnap)
            return new GeometryPoint(x, y);

        if (TrySnapVertex(x, y, out var vertex))
            return vertex;

        if (TwoLineCrossing(x, y) is GeometryPoint crossing)
            return crossing;

        if (TrySnapEdgeMeeting(x, y, out var edge))
            return edge;

        if (TryBandGuideline(x, y, out var band))
            return band;

        var ortho = Ortho(x, y);
        if (ortho.X != x || ortho.Y != y)
            return ortho;

        var locked = GeometryGuideLock(x, y);
        if (DistanceToCrossing(x, y, locked) <= VertexSnapViewPixels)
            return locked;

        return new GeometryPoint(x, y);
    }

    private void NoteOpenDraftVertices(
        double x,
        double y,
        double scale,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        if (ArmedToolId != LinearToolId)
            return;

        var points = Draft.Points;
        for (var i = 0; i < points.Count; i++)
        {
            if (DraftGuideThrough(i))
                continue;

            NoteSnapVertex(x, y, scale, points[i], ref nearest, ref nearestDistance);
        }
    }

    private bool TrySnapEdgeMeeting(double x, double y, out GeometryPoint meeting)
    {
        meeting = default;
        if (Draft.Points.Count < 1)
            return false;

        GeometryPoint? nearest = null;
        var nearestDistance = double.PositiveInfinity;
        var origin = Draft.Points[^1];
        NoteRubberBand(x, y, origin, ref nearest, ref nearestDistance);
        NoteDraftEdges(x, y, origin, ref nearest, ref nearestDistance);
        if (nearest is not GeometryPoint found)
            return false;

        meeting = found;
        return true;
    }

    private void NoteDraftEdges(
        double x,
        double y,
        GeometryPoint origin,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        var points = Draft.Points;
        var dx = x - origin.X;
        var dy = y - origin.Y;
        if (dx == 0 && dy == 0)
            return;

        for (var i = 1; i < points.Count; i++)
        {
            if (TryRubberMeeting(origin, dx, dy, x, y, points[i - 1], points[i], out var hit))
                NoteMeeting(x, y, hit, ref nearest, ref nearestDistance);
        }
    }
}
