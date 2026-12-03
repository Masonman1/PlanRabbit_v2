namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryRecordCancel()
    {
        Stop();
        GeometrySelectClear(false, false);
    }
}
