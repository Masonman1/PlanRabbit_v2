using System.Data.Common;
using System.IO;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public IReadOnlyList<GeometrySection> Sections { get; private set; } = new List<GeometrySection>();

    private GeometryStore? JobGeometryStore(string folder)
    {
        if (!JobStore.TryCanonical(folder, out var canonical) || !JobStore.IsComplete(canonical))
            return null;

        return new GeometryStore(Path.Combine(canonical, "project.sqlite"));
    }

    private bool JobOpen()
    {
        var host = HostWindow();
        return host is not null
            && host.Session.Phase == JobSession.State.Open
            && JobStore.PathsEqual(host.Session.Folder, _folder);
    }

    private bool PageStillStored(string? pageId)
    {
        if (!JobOpen() || string.IsNullOrEmpty(pageId))
            return false;

        foreach (var row in new PageStore().ListFor(_folder))
        {
            if (row.Id == pageId)
                return true;
        }

        return false;
    }

    private bool LoadStoredPage(string pageId)
    {
        if (!PageStillStored(pageId))
            return false;

        var store = JobGeometryStore(_folder);
        if (store is null)
            return false;

        while (true)
        {
            try
            {
                Sections = store.LoadPage(pageId);
                GeometrySelectClear(false, false);
                return true;
            }
            catch (Exception error) when ((error is IOException or DbException) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(HostWindow(), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return false;
            }
            catch (Exception error) when (error is IOException or DbException)
            {
                return false;
            }
        }
    }

    internal void ShowStoredSections(string pageId)
    {
        LoadStoredPage(pageId);
        ApplyStoredScale(pageId);
        RefreshLineWidth();
        RebuildSnapCandidates();
        _pageStroke?.InvalidateVisual();
    }
}
