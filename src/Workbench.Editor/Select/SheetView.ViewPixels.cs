namespace Workbench.Editor;

public partial class SheetView
{
    private double ViewPixels(double x0, double y0, double x1, double y1)
    {
        var dx = x1 - x0;
        var dy = y1 - y0;
        var distance = Math.Sqrt((dx * dx) + (dy * dy)) * ViewScale();
        if (!double.IsFinite(distance))
            return double.PositiveInfinity;

        return distance;
    }
}
