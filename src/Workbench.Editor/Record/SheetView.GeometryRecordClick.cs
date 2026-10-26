using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const string LinearToolId = "Linear";

    public string ArmedToolId { get; set; } = "";

    public GeometryDraft Draft { get; private set; } = new();

    public void GeometryRecordClick(double x, double y)
    {
        if (ArmedToolId != LinearToolId)
            return;

        Draft.Points.Add(new GeometryPoint(x, y));
    }
}
