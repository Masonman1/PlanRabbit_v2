namespace Workbench.Editor;

public partial class SheetView
{
    private bool _circleClosed;

    private bool ArcEndHitsStart(double x, double y)
    {
        if (_arcStartIndex < 0 || _arcStartIndex >= DraftPoints.Count)
            return false;

        var start = DraftPoints[_arcStartIndex];
        return ViewPixels(x, y, start.X, start.Y) <= VertexSnapViewPixels;
    }
}
