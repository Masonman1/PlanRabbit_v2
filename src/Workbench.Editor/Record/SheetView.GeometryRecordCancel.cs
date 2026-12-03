namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryRecordCancel()
    {
        Stop();
        if (_mode == SheetMode.Recording)
            GeometrySelectClear(false, false);
    }
}
