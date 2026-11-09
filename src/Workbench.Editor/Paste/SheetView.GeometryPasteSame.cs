using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public bool GeometryPasteSame(GeometryPoint pointer)
    {
        var paste = _paste;
        if (paste is not { Armed: true, SameInstance: true })
            return false;

        if (!double.IsFinite(pointer.X) || !double.IsFinite(pointer.Y))
            return false;

        var pageId = PasteTargetPage();
        if (string.IsNullOrEmpty(pageId))
            return false;

        if (!GeometryPasteScale(pageId))
            return false;

        var store = JobGeometryStore();
        if (store is null)
            return false;

        var target = new GeometryInstance
        {
            Id = paste.Source.Id,
            ToolId = paste.Source.ToolId ?? "",
            Name = paste.Source.Name ?? "",
            Color = paste.Source.Color ?? "",
            Type = paste.Source.Type ?? ""
        };
        return PasteLoop(store, target, paste, pageId, pointer);
    }
}
