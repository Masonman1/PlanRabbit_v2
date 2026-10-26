using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public List<GeometrySection> Selection { get; } = new();

    public void GeometrySelectClick(double x, double y)
    {
        GeometrySection? nearest = null;
        var nearestDistance = double.PositiveInfinity;

        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            for (var i = 1; i < section.Points.Count; i++)
            {
                var distance = DistanceToEdge(x, y, section.Points[i - 1], section.Points[i]);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = section;
                }
            }
        }

        Selection.Clear();
        if (nearest is not null && nearestDistance <= 8)
            Selection.Add(nearest);
    }

    private static double DistanceToEdge(double x, double y, GeometryPoint start, GeometryPoint end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var lengthSquared = (dx * dx) + (dy * dy);
        if (lengthSquared == 0)
        {
            var px = x - start.X;
            var py = y - start.Y;
            return Math.Sqrt((px * px) + (py * py));
        }

        var t = ((x - start.X) * dx + (y - start.Y) * dy) / lengthSquared;
        if (t < 0)
            t = 0;
        else if (t > 1)
            t = 1;

        var cx = start.X + (t * dx);
        var cy = start.Y + (t * dy);
        var ex = x - cx;
        var ey = y - cy;
        return Math.Sqrt((ex * ex) + (ey * ey));
    }
}
