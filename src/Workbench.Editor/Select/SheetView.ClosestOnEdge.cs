using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private static GeometryPoint ClosestOnEdge(
        double x,
        double y,
        GeometryPoint start,
        double ex,
        double ey)
    {
        var lengthSquared = (ex * ex) + (ey * ey);
        if (lengthSquared == 0)
            return start;

        var along = ((x - start.X) * ex + (y - start.Y) * ey) / lengthSquared;
        if (along < 0)
            along = 0;
        else if (along > 1)
            along = 1;

        return new GeometryPoint(0, 0, start.X + (along * ex), start.Y + (along * ey));
    }
}
