using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private GeometryPoint? CrossingMark(double x, double y)
    {
        if (!VertexSnap)
            return null;

        if (!TryGuidelineCrossings(SnapCandidates, out var olderVertical, out var newerVertical))
            return null;

        var winner = SnapWinner(x, y);
        if (winner != olderVertical && winner != newerVertical)
            return null;

        if (DistanceToCrossing(x, y, winner) > VertexSnapViewPixels)
            return null;

        return winner;
    }

    private double DistanceToCrossing(double x, double y, GeometryPoint point)
    {
        return ViewPixels(x, y, point.X, point.Y);
    }
}
