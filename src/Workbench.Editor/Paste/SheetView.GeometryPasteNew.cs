using System.Data.Common;
using System.IO;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public bool GeometryPasteNew(GeometryPoint pointer)
    {
        var paste = _paste;
        if (paste is not { Armed: true } || paste.SameInstance)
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

        var created = new GeometryInstance
        {
            Id = Guid.NewGuid().ToString("D"),
            ToolId = paste.Source.ToolId ?? "",
            Name = (paste.Source.Name ?? "") + " copy",
            Color = paste.Source.Color ?? "",
            Type = paste.Source.Type ?? ""
        };
        if (paste.Source.Bag is not null)
            GeometryBagCopy.Copy(paste.Source.Bag, created);

        try
        {
            store.WriteInstance(created);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            LoadStoredPage(pageId);
            return false;
        }

        return PasteLoop(store, created, paste, pageId, pointer);
    }
}
