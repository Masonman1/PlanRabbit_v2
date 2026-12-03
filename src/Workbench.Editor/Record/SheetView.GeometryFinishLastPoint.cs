namespace Workbench.Editor;

public partial class SheetView
{
    private void AttachLastPointInput()
    {
        EnsureModeMove();
    }

    // The first half of a double-click already stored this point.
    private void DropDuplicateFinishPoint()
    {
        if (Draft.Points.Count < 2 || DraftPointEndsArc(Draft.Points.Count - 1))
            return;

        var before = Draft.Points[Draft.Points.Count - 2];
        var last = Draft.Points[Draft.Points.Count - 1];
        if (DragViewPixels(before.X, before.Y, last.X, last.Y) > VertexDragSlop)
            return;

        Draft.Points.RemoveAt(Draft.Points.Count - 1);
        UnplugRecordingPoint(last);
    }
}
