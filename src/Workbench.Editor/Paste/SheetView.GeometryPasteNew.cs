using System.Data.Common;
using System.IO;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryPasteNew(GeometryPoint pointer)
    {
        if (_paste is not { Armed: true } || _paste.SameInstance)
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
            ToolId = _paste.Source.ToolId ?? "",
            Name = (_paste.Source.Name ?? "") + " copy",
            Color = _paste.Source.Color ?? "",
            Type = _paste.Source.Type ?? ""
        };
        if (_paste.Source.Bag is not null)
            GeometryBagCopy.Copy(_paste.Source.Bag, created);

        try
        {
            store.WriteInstance(created);
            ApplyStoredScale(pageId);
            var rate = FeetPerPaperInch(pageId);
            double? scale = rate == 0 ? null : rate;
            foreach (var section in _paste.Place(pointer, pageId))
                store.WriteSection(created, section, scale);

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
