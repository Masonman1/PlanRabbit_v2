using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _pageTreeFilling;

    private int _pageTreeFillHold;

    public void LoadPagePane(string? shownPageId = null)
    {
        SyncSheetJob();
        PageTree.ClearEdit();
        PageTree.ClearPress();
        _pageTreeAnchor = null;
        _shownHighlightPage = "";
        var roots = BuildPageTree();
        EnsurePageTreeToggleHook();
        IReadOnlyList<OpenTabRow>? stored = null;
        var folder = JobStore.FolderOf(OpenJob.HeldFolder());
        if (_sheetTabsOpen.Count == 0 && JobStore.IsJobOpen(folder))
            stored = new OpenTab().ReadFor(folder);

        var pageId = LastPage.ShownPage(shownPageId ?? ShownTabPageId());
        PageTreeNode? shown = null;
        if (stored is null || stored.Count == 0)
        {
            if (!string.IsNullOrEmpty(pageId))
                shown = FindPage(roots, pageId);
        }

        _pageTreeFilling = true;
        _pageVisible.Clear();
        PageTree.ItemsSource = roots;
        ApplyPageTreeQuery();
        if (shown is not null)
            SelectPageNode(shown);

        _pageTreeFilling = false;
        if (stored is not null && stored.Count > 0)
            ReopenStoredTabs(stored);
        else if (shown is not null)
        {
            OpenListed(shown);
            var shownId = shown.Id;
            Dispatcher.BeginInvoke(
                new Action(() => SelectShownPage(shownId)),
                DispatcherPriority.Loaded);
        }

        ReloadInstanceLists();
    }

    public void ClearPagePane()
    {
        SyncSheetJob();
        _pageTreeFilling = true;
        PageTree.ClearEdit();
        PageTree.ClearPress();
        _pageTreeAnchor = null;
        _shownHighlightPage = "";
        _pageVisible.Clear();
        PageTree.ItemsSource = null;
        _pageTreeFilling = false;
        ReloadInstanceLists();
    }

    public void ShowRenamedTitle(PageRenameRow renamed)
    {
        if (renamed is null || string.IsNullOrEmpty(renamed.Id))
            return;

        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        var node = FindPage(roots, renamed.Id);
        if (node is null)
            return;

        node.Name = renamed.Title ?? "";
        node.FilePath = renamed.FilePath ?? "";
        RenameSheetTab(renamed.Id, renamed.Title, renamed.FilePath);
    }

    private void HoldPageFill()
    {
        _pageTreeFillHold++;
        _pageTreeFilling = true;
    }

    private void ReleasePageFill()
    {
        if (_pageTreeFillHold > 0)
            _pageTreeFillHold--;

        if (_pageTreeFillHold == 0)
            _pageTreeFilling = false;
    }

    private static ObservableCollection<PageTreeNode> BuildPageTree()
    {
        var roots = new ObservableCollection<PageTreeNode>();
        var folder = JobStore.FolderOf(OpenJob.HeldFolder());
        if (!JobStore.IsJobOpen(folder))
            return roots;

        List<PageRenameRow> pages;
        IReadOnlyList<PageGroupRow> groups;
        IReadOnlyList<PageGroupPageRow> membership;
        try
        {
            pages = new PageStore().ListFor(folder)
                .OrderBy(page => page.SortOrder)
                .ThenBy(page => page.Id, StringComparer.Ordinal)
                .ToList();
            groups = new PageGroup().ListFor(folder);
            membership = new PageGroup().PagesFor(folder);
        }
        catch (Exception)
        {
            return roots;
        }

        var groupOf = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in membership)
        {
            if (!string.IsNullOrEmpty(row.PageId))
                groupOf[row.PageId] = row.GroupId ?? "";
        }

        var folders = new Dictionary<string, PageTreeNode>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            folders[group.Id] = new PageTreeNode
            {
                Kind = PageTreeKind.Folder,
                Id = group.Id,
                Name = group.Name ?? "",
                ParentId = group.ParentId ?? ""
            };
        }

        foreach (var group in groups)
        {
            var node = folders[group.Id];
            var parentId = group.ParentId ?? "";
            if (parentId.Length > 0
                && parentId != group.Id
                && folders.TryGetValue(parentId, out var parent))
            {
                node.Parent = parent;
                parent.Children.Add(node);
            }
            else
            {
                node.ParentId = "";
                roots.Add(node);
            }
        }

        foreach (var page in pages)
        {
            var node = new PageTreeNode
            {
                Kind = PageTreeKind.Page,
                Id = page.Id,
                Name = page.Title ?? "",
                FilePath = page.FilePath ?? ""
            };
            var parentId = groupOf.TryGetValue(page.Id, out var groupId) ? groupId : "";
            if (parentId.Length > 0 && folders.TryGetValue(parentId, out var parent))
            {
                node.Parent = parent;
                node.ParentId = parentId;
                parent.Children.Add(node);
            }
            else
            {
                roots.Add(node);
            }
        }

        return roots;
    }
}
