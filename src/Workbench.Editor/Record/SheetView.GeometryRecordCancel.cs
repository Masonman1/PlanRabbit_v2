namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryRecordCancel()
    {
        Esc();
        GeometrySelectClear(false, false);
    }

    public void CommitPlacedPoints()
    {
        Stop();
    }
}
