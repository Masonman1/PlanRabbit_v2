using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public const string FreehandKind = "Freehand";

    public const string BoxKind = "Box";

    public void SetDraftKind(string kind)
    {
        var current = CurrentDraft();
        StoreFacts(
            new GeometryDraftFact(false, Array.Empty<GeometryPoint>(), kind ?? "", current.InstanceId, current.PageId),
            CurrentSelection(),
            CurrentPointer());
        ResetArcScratch();
    }
}
