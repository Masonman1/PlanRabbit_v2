using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const string LinearToolId = "Linear";

    private const double VertexSnapViewPixels = 8;

    public string ArmedToolId { get; set; } = "";

    public GeometryDraft Draft { get; private set; } = new();

    public void GeometryRecordClick(double x, double y)
    {
        if (ArmedToolId != LinearToolId)
            return;

        var snapped = SnapWinner(x, y);
        Draft.Points.Add(snapped);
        if (Guidelines.Count > 0)
            ClearGuidelines();

        PlugRecordingPoint(snapped);
        if (Draft.Points.Count >= 2)
            PlugRecordingEdge(Draft.Points[Draft.Points.Count - 2], snapped);
    }

    private void AttachFreehandInput()
    {
        EnsureModeMove();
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
