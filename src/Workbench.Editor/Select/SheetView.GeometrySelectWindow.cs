namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometrySelectWindow(double x1, double y1, double x2, double y2)
    {
        if (ArmedToolId == LinearToolId)
            return;

        var left = Math.Min(x1, x2);
        var right = Math.Max(x1, x2);
        var top = Math.Min(y1, y2);
        var bottom = Math.Max(y1, y2);

        foreach (var section in Sections)
        {
            if (Selection.Contains(section))
                continue;

            foreach (var point in section.Points)
            {
                if (point.X < left || point.X > right || point.Y < top || point.Y > bottom)
                    continue;

                Selection.Add(section);
                break;
            }
        }
    }
}
