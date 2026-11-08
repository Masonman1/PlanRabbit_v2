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

    private bool LoadStoredPage(string pageId)
    {
        if (string.IsNullOrEmpty(pageId))
            return false;

        var store = JobGeometryStore();
        if (store is null)
            return false;

        try
        {
            var loaded = store.LoadPage(pageId);
            if (loaded.Count == 0)
                return false;

            Sections = loaded;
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
        if (!LoadStoredPage(pageId))
        {
            Sections = new List<GeometrySection>();
            GeometrySelectClear(false, false);
        }

        ApplyStoredScale(pageId);
        _pageStroke?.InvalidateVisual();
    }
}
