using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const string LinearToolId = "Linear";

    private const double VertexSnapViewPixels = 8;

    public void GeometryRecordClick(double x, double y)
    {
        var snapped = SnapWinner(x, y);
        AppendDraftPoint(snapped);
        if (Guidelines.Count > 0)
            ClearGuidelines();

        PlugRecordingPoint(snapped);
        if (DraftPoints.Count >= 2)
            PlugRecordingEdge(DraftPoints[DraftPoints.Count - 2], snapped);
    }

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
