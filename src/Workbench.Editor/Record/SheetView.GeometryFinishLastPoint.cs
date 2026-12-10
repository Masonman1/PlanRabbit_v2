using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    // The first half of a double-click already stored this point.
    private bool DropDuplicate(List<GeometryPoint> points, out GeometryPoint dropped)
    {
        dropped = default;
        if (points.Count < 2 || DraftPointEndsArc(points.Count - 1))
            return false;

        var before = points[points.Count - 2];
        var last = points[points.Count - 1];
        if (ViewPixels(before.X, before.Y, last.X, last.Y) > VertexDragSlop)
            return false;

        points.RemoveAt(points.Count - 1);
        dropped = last;
        return true;
    }
}
