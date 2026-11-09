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
        ApplyStoredScale(pageId);
        var rate = FeetPerPaperInch(pageId);
        double? scale = rate == 0 ? null : rate;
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
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            LoadStoredPage(pageId);
            return false;
        }
    }
}
