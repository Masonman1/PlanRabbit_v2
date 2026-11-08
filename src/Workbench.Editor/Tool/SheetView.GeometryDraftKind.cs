using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public const string FreehandKind = "Freehand";

    public const string BoxKind = "Box";

    public string DraftKind { get; private set; } = "";

    public void SetDraftKind(string kind)
    {
        DraftKind = kind ?? "";
        Draft = new GeometryDraft();
        BindRecordDraft();
    }

    public void ArmLinearDraft()
    {
        ArmedToolId = LinearToolId;
        Draft = new GeometryDraft();
        BindRecordDraft();
    }
}
