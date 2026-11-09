using System.Data.Common;
using System.IO;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryPasteNew(GeometryPoint pointer)
    {
        var paste = _paste;
        if (paste is not { Armed: true } || paste.SameInstance)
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
            return;
        }

        PasteLoop(store, created, paste, pageId, pointer);
    }
}
