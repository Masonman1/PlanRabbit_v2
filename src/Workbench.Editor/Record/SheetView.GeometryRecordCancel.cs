namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryRecordCancel()
    {
        Stop(_recordInstanceId);
        if (_mode == SheetMode.Recording)
            GeometrySelectClear(false, false);
    }
}
