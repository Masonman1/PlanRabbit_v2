using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public static bool VertexSnap { get; set; }

    public GeometryPoint Snap(double x, double y)
    {
        if (!VertexSnap)
            return new GeometryPoint(x, y);

        GeometryPoint? nearest = null;
        var nearestDistance = double.PositiveInfinity;

        foreach (var section in Sections)
        {
            foreach (var point in section.Points)
            {
                var dx = point.X - x;
                var dy = point.Y - y;
                var distance = Math.Sqrt((dx * dx) + (dy * dy));
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = point;
                }
            }
        }

        if (nearest is GeometryPoint vertex && nearestDistance <= 10)
            return vertex;

        return new GeometryPoint(x, y);
    }
}
