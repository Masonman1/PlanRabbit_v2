using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryRecordMove(double x, double y)
    {
        if (ArmedToolId != LinearToolId || Draft.Points.Count < 1)
            return;

        if (SnapCrossing(x, y) is GeometryPoint crossing)
            Draft.RubberBandEnd = crossing;
        else if (SnapEdge(x, y) is GeometryPoint meeting)
            Draft.RubberBandEnd = meeting;
        else
            Draft.RubberBandEnd = GeometryGuideLock(x, y);
    }
}
