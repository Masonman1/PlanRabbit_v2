namespace Workbench.Editor;

public partial class MainWindow
{
    private void ClearNextFinish(string instanceId)
    {
        // Sheet teardown clears the window tool before this runs, and that drop writes nothing.
        if (ArmedToolId.Length > 0)
            Sheet.Stop(instanceId);
    }
}
