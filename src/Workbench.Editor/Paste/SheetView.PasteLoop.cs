using System.Data.Common;
using System.IO;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool PasteLoop(
        GeometryStore store,
        GeometryInstance instance,
        GeometryPaste paste,
        string pageId,
        GeometryPoint pointer)
    {
        if (!PageStillStored(pageId))
            return false;

        ApplyStoredScale(pageId);
        var rate = FeetPerPaperInch(pageId);
        double? scale = rate == 0 ? null : rate;
        while (true)
        {
            try
            {
                var wrote = false;
                foreach (var section in paste.Place(pointer, pageId))
                {
                    store.WriteSection(instance, section, scale);
                    wrote = true;
                }

                LoadStoredPage(pageId);
                return wrote;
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
    }
}
