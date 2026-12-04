using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double OrthoAngleStep = 5;

    public bool OrthoOn { get; set; }

    public bool Angle45 { get; set; }

    public bool Angle30 { get; set; }

    public bool Angle15 { get; set; }

    public GeometryPoint Ortho(double x, double y)
    {
        if (Draft.Points.Count < 1)
            return new GeometryPoint(0, 0, x, y);

        return Ortho(Draft.Points[^1], x, y);
    }

    private GeometryPoint Ortho(GeometryPoint origin, double x, double y)
    {
        if (!OrthoOn)
            return new GeometryPoint(0, 0, x, y);

        var dx = x - origin.X;
        var dy = y - origin.Y;
        if (dx == 0 && dy == 0)
            return new GeometryPoint(0, 0, x, y);

        var pointerDegrees = Math.Atan2(dy, dx) * 180 / Math.PI;
        if (pointerDegrees < 0)
            pointerDegrees += 360;

        var steps = new double[4];
        var stepCount = 0;
        steps[stepCount++] = 90;
        if (Angle45)
            steps[stepCount++] = 45;
        if (Angle30)
            steps[stepCount++] = 30;
        if (Angle15)
            steps[stepCount++] = 15;

        var nearestDegrees = 0d;
        var nearestDelta = double.PositiveInfinity;
        for (var i = 0; i < stepCount; i++)
        {
            var candidate = NearestAngle(pointerDegrees, steps[i], out var delta);
            if (delta < nearestDelta)
            {
                nearestDelta = delta;
                nearestDegrees = candidate;
            }
        }

        if (nearestDelta > OrthoAngleStep)
            return new GeometryPoint(0, 0, x, y);

        var radians = nearestDegrees * Math.PI / 180;
        var cos = Math.Cos(radians);
        var sin = Math.Sin(radians);
        var along = (dx * cos) + (dy * sin);
        return new GeometryPoint(0, 0, origin.X + (along * cos), origin.Y + (along * sin));
    }

    private static double NearestAngle(double pointerDegrees, double step, out double delta)
    {
        var candidate = Math.Round(pointerDegrees / step) * step;
        delta = Math.Abs(pointerDegrees - candidate);
        if (delta > 180)
            delta = 360 - delta;

        if (candidate >= 360)
            candidate -= 360;

        return candidate;
    }
}
