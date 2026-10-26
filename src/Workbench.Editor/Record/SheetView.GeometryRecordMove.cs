using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public GeometryPoint? RubberBandEnd { get; private set; }

    public void GeometryRecordMove(double x, double y)
    {
        if (ArmedToolId != LinearToolId || Draft.Points.Count < 1)
            return;

        RubberBandEnd = new GeometryPoint(x, y);
    }
}
