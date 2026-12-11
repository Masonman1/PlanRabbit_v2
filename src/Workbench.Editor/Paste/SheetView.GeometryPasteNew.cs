using System.Data.Common;
using System.IO;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public bool GeometryPasteNew(GeometryPoint pointer, string pageId)
    {
        var paste = _paste;
        if (paste is not { Armed: true } || paste.SameInstance)
            return false;

        if (!double.IsFinite(pointer.X) || !double.IsFinite(pointer.Y))
            return false;

        pageId ??= "";
        if (string.IsNullOrEmpty(pageId))
            return false;

        if (!GeometryPasteScale(pageId))
            return false;

        if (!PageStillStored(pageId))
            return false;

        var store = JobGeometryStore(_folder);
        if (store is null)
            return false;

        var created = new GeometryInstance
        {
            Id = Guid.NewGuid().ToString("D"),
            ToolId = paste.Source.ToolId ?? "",
            Type = paste.Source.Type ?? ""
        };
        var sourceName = store.ReadBagValue(paste.Source.Id, AppCatalog.ScaffoldName);
        var sourceColor = store.ReadBagValue(paste.Source.Id, AppCatalog.ScaffoldColor);

        while (true)
        {
            try
            {
                var catalog = new AppCatalog();
                store.WriteInstance(
                    created,
                    (sourceName ?? "") + " copy",
                    sourceColor ?? "",
                    store.ReadInstanceSeed(created, catalog));
                break;
            }
            catch (Exception error) when ((error is IOException or DbException) && ExternalFault.Is(error))
            {
                var choice = ExternalFault.Show(HostWindow(), error.Message, ExternalFault.Escape.Cancel);
                LoadStoredPage(pageId);
                if (choice == ExternalFault.Choice.Retry)
                    continue;

                return false;
            }
            catch (Exception error) when (error is IOException or DbException)
            {
                LoadStoredPage(pageId);
                return false;
            }
        }

        return PasteLoop(store, created, paste, pageId, pointer);
    }
}
