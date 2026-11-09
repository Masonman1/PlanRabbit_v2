namespace Workbench.Editor;

public partial class SheetView
{
    private bool _circleClosed;

    public bool GeometryRecordCircle(double x, double y)
    {
        BindRecordDraft();
        if (_circleClosed || _arcPhase != ArcEndPhase)
            return false;

        if (_arcStartIndex < 0 || _arcStartIndex >= Draft.Points.Count)
            return false;

        var start = Draft.Points[_arcStartIndex];
        if (!ArcEndHitsStart(x, y))
            return false;

        Draft.Points.Add(start);
        RememberArcEnd(Draft.Points.Count - 1);
        _arcPhase = 0;
        _circleClosed = true;
        Draft.RubberBandEnd = null;
        FinishFreehandDraft();
        return true;
    }

    private bool ArcEndHitsStart(double x, double y)
    {
        if (_arcStartIndex < 0 || _arcStartIndex >= Draft.Points.Count)
            return false;

        var start = Draft.Points[_arcStartIndex];
        return ViewPixels(x, y, start.X, start.Y) <= VertexSnapViewPixels;
    }
}
