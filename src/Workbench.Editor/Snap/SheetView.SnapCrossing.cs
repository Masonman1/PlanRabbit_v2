using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double SnapCrossingPixels = 8;
    private const double SnapVertexPixels = 10;

    public GeometryPoint? SnapCrossing(double x, double y)
    {
        if (ArmedToolId != LinearToolId || !VertexSnap)
            return null;

        if (VertexInsideSnapRange(x, y) || Guidelines.Count < 2)
            return null;

        var older = Guidelines[0];
        var newer = Guidelines[1];
        var olderVertical = new GeometryPoint(older.X, newer.Y);
        var newerVertical = new GeometryPoint(newer.X, older.Y);
        var olderDistance = DistanceToCrossing(x, y, olderVertical);
        var newerDistance = DistanceToCrossing(x, y, newerVertical);

        var crossing = olderVertical;
        var distance = olderDistance;
        if (newerDistance < olderDistance)
        {
            crossing = newerVertical;
            distance = newerDistance;
        }

        if (distance <= SnapCrossingPixels)
            return crossing;

        return null;
    }

    private bool VertexInsideSnapRange(double x, double y)
    {
        foreach (var section in Sections)
        {
            foreach (var point in section.Points)
            {
                if (DistanceToCrossing(x, y, point) <= SnapVertexPixels)
                    return true;
            }
        }

        return false;
    }

    private static double DistanceToCrossing(double x, double y, GeometryPoint point)
    {
        var dx = point.X - x;
        var dy = point.Y - y;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }
}
