using System.Data.Common;
using System.IO;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private void PasteLoop(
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
            foreach (var section in paste.Place(pointer, pageId))
                store.WriteSection(instance, section, scale);

            LoadStoredPage(pageId);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            LoadStoredPage(pageId);
        }
    }
}
