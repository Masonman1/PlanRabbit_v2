using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private GeometryPoint? CrossingMark(double x, double y)
    {
        if (Draft.RubberBandEnd is not GeometryPoint end)
            return null;

        if (end.X == x && end.Y == y)
            return null;

        return end;
    }

    private double DistanceToCrossing(double x, double y, GeometryPoint point)
    {
        return ViewPixels(x, y, point.X, point.Y);
    }
}
