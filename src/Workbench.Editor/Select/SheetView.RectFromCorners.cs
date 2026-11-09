using System.Windows;

namespace Workbench.Editor;

public partial class SheetView
{
    private static Rect RectFromCorners(double x1, double y1, double x2, double y2)
    {
        return new Rect(
            new Point(Math.Min(x1, x2), Math.Min(y1, y2)),
            new Point(Math.Max(x1, x2), Math.Max(y1, y2)));
    }
}
