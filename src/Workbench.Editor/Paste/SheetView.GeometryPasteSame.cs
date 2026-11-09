using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryPasteSame(GeometryPoint pointer)
    {
        var paste = _paste;
        if (paste is not { Armed: true, SameInstance: true })
            return;

        if (!double.IsFinite(pointer.X) || !double.IsFinite(pointer.Y))
            return;

        var pageId = PasteTargetPage();
        if (string.IsNullOrEmpty(pageId))
            return;

        if (!GeometryPasteScale(pageId))
            return;

        var store = JobGeometryStore();
        if (store is null)
            return;

        var target = new GeometryInstance
        {
            Id = paste.Source.Id,
            ToolId = paste.Source.ToolId ?? "",
            Name = paste.Source.Name ?? "",
            Color = paste.Source.Color ?? "",
            Type = paste.Source.Type ?? ""
        };
        PasteLoop(store, target, paste, pageId, pointer);
    }
}
