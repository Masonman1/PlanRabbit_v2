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
        if (x != start.X || y != start.Y)
            return false;

        Draft.Points.Add(start);
        RememberArcEnd(Draft.Points.Count - 1);
        _arcPhase = 0;
        _circleClosed = true;
        Draft.RubberBandEnd = null;
        return true;
    }
}
