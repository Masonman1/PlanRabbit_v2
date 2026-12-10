using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double VertexSnapViewPixels = 8;

    public static bool VertexSnap { get; set; }

    private void NoteSnapVertex(
        double x,
        double y,
        GeometryPoint point,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        var viewDistance = ViewPixels(x, y, point.X, point.Y);
        if (viewDistance > VertexSnapViewPixels || viewDistance >= nearestDistance)
            return;

        nearestDistance = viewDistance;
        nearest = point;
    }
}
