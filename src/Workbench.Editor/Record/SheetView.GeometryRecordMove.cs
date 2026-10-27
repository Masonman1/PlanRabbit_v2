using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryRecordMove(double x, double y)
    {
        if (ArmedToolId != LinearToolId || Draft.Points.Count < 1)
            return;

        Draft.RubberBandEnd = SnapCrossing(x, y) is GeometryPoint crossing ? crossing : GeometryGuideLock(x, y);
    }
}
