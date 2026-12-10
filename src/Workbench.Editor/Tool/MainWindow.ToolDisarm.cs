namespace Workbench.Editor;

public partial class MainWindow
{
    public void ToolDisarm()
    {
        Sheet.GeometryRecordCancel();
    }

    private bool ToolIsArmed()
    {
        return !string.IsNullOrEmpty(ArmedToolId);
    }
}
