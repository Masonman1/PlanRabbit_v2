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
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        var dx = point.X - x;
        var dy = point.Y - y;
        var distance = Math.Sqrt((dx * dx) + (dy * dy)) * scale;
        if (!double.IsFinite(distance))
            return double.PositiveInfinity;

        return distance;
    }
}
