using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometrySelectClear(bool control, bool shift)
    {
        if (control || shift)
            return;

        SetSelection(GeometrySelectionFact.Empty);
        InvalidateOverlay();
    }
}
