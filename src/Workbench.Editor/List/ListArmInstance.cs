using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    public GeometryInstance? NextFinish { get; internal set; }

    private void ClearNextFinish()
    {
        // Sheet teardown clears the window tool before this runs, and that drop writes nothing.
        if (ArmedToolId.Length > 0)
            Sheet.CommitPlacedPoints();

        Sheet.ReleaseNextFinish();
    }
}
