namespace Workbench.Editor;

public partial class SheetView
{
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
}
