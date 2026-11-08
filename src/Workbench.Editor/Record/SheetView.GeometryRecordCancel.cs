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
}
