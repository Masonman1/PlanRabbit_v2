using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryRecordBox(double x, double y)
    {
        if (DraftKind != BoxKind)
            return;

        if (!double.IsFinite(x) || !double.IsFinite(y) || DraftPoints.Count != 0)
            return;

        AppendDraftPoint(BoxCorner(x, y));
        if (Guidelines.Count > 0)
            ClearGuidelines();
    }
}
