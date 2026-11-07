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
        if (x == start.X && y == start.Y)
            return true;

        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        var dx = (x - start.X) * scale;
        var dy = (y - start.Y) * scale;
        return double.IsFinite(dx)
            && double.IsFinite(dy)
            && (dx * dx) + (dy * dy) <= VertexSnapViewPixels * VertexSnapViewPixels;
    }
}
