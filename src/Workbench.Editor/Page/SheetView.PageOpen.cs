using System.Data.Common;
using System.IO;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private readonly GeometryStore _geometryStore;

    public SheetView(GeometryStore geometryStore)
    {
        _geometryStore = geometryStore;
    }

    public IReadOnlyList<GeometrySection> Sections { get; private set; } = new List<GeometrySection>();

    private GeometryStore? JobGeometryStore()
    {
        if (_geometryStore is not null)
            return _geometryStore;

        var folder = JobStore.FolderOf(OpenJob.HeldFolder());
        if (!JobStore.IsJobOpen(folder) || string.IsNullOrWhiteSpace(folder))
            return null;

        try
        {
            return new GeometryStore(Path.Combine(folder, "project.sqlite"));
        }
        catch (Exception error) when (error is IOException or ArgumentException)
        {
            return null;
        }
    }

    private bool LoadStoredPage(string pageId)
    {
        if (string.IsNullOrEmpty(pageId))
            return false;

        var store = JobGeometryStore();
        if (store is null)
            return false;

        try
        {
            Sections = store.LoadPage(pageId);
            GeometrySelectClear(false, false);
            return true;
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return false;
        }
    }

    internal void ShowStoredSections(string pageId)
    {
        LoadStoredPage(pageId);
        ApplyStoredScale(pageId);
        _pageStroke?.InvalidateVisual();
    }
}
