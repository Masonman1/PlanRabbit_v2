using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool EdgeHit(double x, double y, out GeometrySection? section, out int edge, out GeometryPoint point)
    {
        section = null;
        edge = -1;
        point = default;
        if (HitDragVertex(x, y, out _, out _))
            return false;

        if (!TryNearestSection(x, y, out section) || section is null || _nearestEdge < 0)
            return false;

        edge = _nearestEdge;
        point = _nearestEdgePoint;
        return true;
    }
}
