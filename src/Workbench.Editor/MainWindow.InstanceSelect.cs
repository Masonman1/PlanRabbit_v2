using System.Data.Common;
using System.IO;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void SelectInstance(string instanceId, PageTreeNode? page, bool markPages)
    {
        if (page is not null)
            ShowInstancePage(page);

        Sheet.SelectInstanceSections(instanceId);
        if (markPages)
            MarkInstancePages(instanceId);
    }

    private void ShowInstancePage(PageTreeNode page)
    {
        if (page.Kind == PageTreeKind.Folder || page.IsPending || page.Id.Length == 0)
            return;

        var tab = SelectedSheetTab();
        if (tab is not null && tab.PageId == page.Id && tab.Frame is not null)
            return;

        OpenListed(page);
    }

    private void MarkInstancePages(string instanceId)
    {
        SyncInstanceStructure();
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        var pages = InstanceSectionPages(instanceId);
        ClearMarked(roots, null);
        PageTreeNode? markedAnchor = null;
        if (instanceId.Length > 0 && pages.Count > 0)
        {
            MarkInstancePageNodes(roots, pages);
            foreach (var pair in _instanceNodes)
            {
                if (!string.Equals(pair.Value.InstanceId, instanceId, StringComparison.Ordinal))
                    continue;

                if (!pages.Contains(pair.Value.PageId))
                    continue;

                pair.Key.IsSelected = true;
                markedAnchor ??= pair.Key;
            }
        }

        _pageTreeAnchor = markedAnchor;
    }

    private static void MarkInstancePageNodes(IEnumerable<PageTreeNode> nodes, HashSet<string> pages)
    {
        foreach (var node in nodes)
        {
            if (node.Kind == PageTreeKind.Page && pages.Contains(node.Id))
                node.IsSelected = true;

            if (node.Children.Count > 0)
                MarkInstancePageNodes(node.Children, pages);
        }
    }

    private HashSet<string> InstanceSectionPages(string instanceId)
    {
        var pages = new HashSet<string>(StringComparer.Ordinal);
        if (instanceId.Length == 0)
            return pages;

        var folder = _openFolder;
        if (folder.Length == 0)
            return pages;

        try
        {
            var path = Path.Combine(folder, "project.sqlite");
            foreach (var instance in new GeometryStore(path).LoadJob())
            {
                if (!string.Equals(instance.Id, instanceId, StringComparison.Ordinal))
                    continue;

                foreach (var section in instance.Sections)
                {
                    if (section.PageId.Length > 0)
                        pages.Add(section.PageId);
                }

                break;
            }
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
        }

        return pages;
    }
}
