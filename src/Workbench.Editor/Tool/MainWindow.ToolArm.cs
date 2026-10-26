using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private const string LinearToolId = "Linear";

    public string ArmedToolId { get; set; } = "";

    public GeometryDraft Draft { get; private set; } = new();

    public void ToolArm()
    {
        ArmedToolId = LinearToolId;
        Draft = new GeometryDraft();
    }
}
