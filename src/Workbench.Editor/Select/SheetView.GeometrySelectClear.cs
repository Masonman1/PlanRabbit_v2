namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometrySelectClear(bool control, bool shift)
    {
        if (control || shift)
            return;

        Selection.Clear();
        _pageStroke?.InvalidateVisual();
    }
}
