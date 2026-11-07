using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double GuideLockPixels = 8;

    public GeometryPoint GeometryGuideLock(double x, double y)
    {
        if (ArmedToolId != LinearToolId || !VertexSnap || Guidelines.Count == 0)
            return new GeometryPoint(x, y);

        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        double? lockedX = null;
        var lockedXDistance = double.PositiveInfinity;
        double? lockedY = null;
        var lockedYDistance = double.PositiveInfinity;

        foreach (var vertex in Guidelines)
        {
            var verticalDistance = Math.Abs(vertex.X - x) * scale;
            if (verticalDistance <= GuideLockPixels && verticalDistance < lockedXDistance)
            {
                lockedXDistance = verticalDistance;
                lockedX = vertex.X;
            }

            var horizontalDistance = Math.Abs(vertex.Y - y) * scale;
            if (horizontalDistance <= GuideLockPixels && horizontalDistance < lockedYDistance)
            {
                lockedYDistance = horizontalDistance;
                lockedY = vertex.Y;
            }
        }

        if (lockedX is double lineX && lockedY is double lineY)
            return new GeometryPoint(lineX, lineY);

        if (lockedX is double verticalX)
            return new GeometryPoint(verticalX, y);

        if (lockedY is double horizontalY)
            return new GeometryPoint(x, horizontalY);

        return new GeometryPoint(x, y);
    }
}
