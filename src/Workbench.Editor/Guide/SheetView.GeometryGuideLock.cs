using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double GuideLockPixels = 8;

    private void NoteBandAxis(
        double x,
        double y,
        GeometryPoint origin,
        double dx,
        double dy,
        double line,
        bool vertical,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        var delta = vertical ? dx : dy;
        if (delta == 0)
            return;

        var along = vertical ? origin.X : origin.Y;
        var t = (line - along) / delta;
        if (t < 0 || !double.IsFinite(t))
            return;

        var meeting = vertical
            ? new GeometryPoint(0, 0, line, origin.Y + (t * dy))
            : new GeometryPoint(0, 0, origin.X + (t * dx), line);
        if (!double.IsFinite(meeting.X) || !double.IsFinite(meeting.Y))
            return;

        var distance = DistanceToCrossing(x, y, meeting);
        if (distance > GuideLockPixels || distance >= nearestDistance)
            return;

        nearestDistance = distance;
        nearest = meeting;
    }
}
