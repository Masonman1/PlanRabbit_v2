using System.Data.Common;
using System.IO;
using Workbench.Data;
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

        var store = NewPasteStore();
        if (store is null)
            return;

        var created = new GeometryInstance
        {
            Id = Guid.NewGuid().ToString("D"),
            ToolId = _paste.Source.ToolId,
            Name = _paste.Source.Name + " copy",
            Color = _paste.Source.Color,
            Type = _paste.Source.Type
        };
        if (_paste.Source.Bag is not null)
            GeometryBagCopy.Copy(_paste.Source.Bag, created);

        store.WriteInstance(created);
        var rate = FeetPerPaperInch(pageId);
        double? scale = rate == 0 ? null : rate;
        foreach (var section in _paste.Place(pointer, pageId))
            store.WriteSection(created, section, scale);

        try
        {
            Sections = store.LoadPage(pageId);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
        }
    }

    private GeometryStore? NewPasteStore()
    {
        if (_geometryStore is not null)
            return _geometryStore;

        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return null;

        try
        {
            return new GeometryStore(Path.Combine(JobStore.OpenFolder, "project.sqlite"));
        }
        catch (Exception error) when (error is IOException or ArgumentException)
        {
            return null;
        }
    }
}
