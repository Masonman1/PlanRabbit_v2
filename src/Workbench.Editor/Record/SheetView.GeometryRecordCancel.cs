using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryRecordCancel()
    {
        ArmedToolId = "";
        Draft = new GeometryDraft();
        BindRecordDraft();
        GeometrySelectClear(false, false);
    }

    public void CommitPlacedPoints()
    {
        Draft.RubberBandEnd = null;
        _pageStroke?.InvalidateVisual();
        if (Draft.Points.Count < 2)
            return;

        FinishFreehandDraft();
    }
}
