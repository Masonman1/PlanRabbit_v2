using System.Windows.Controls;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void RememberPageTree(SheetTab? tab)
    {
        if (tab is null)
            return;

        tab.ExpandedFolders = ExpandedFolderIds();
    }

    private void ApplyArrivingPageTree(SheetTab? tab)
    {
        if (tab?.ExpandedFolders is not HashSet<string> folders)
        {
            MarkShownPage();
            return;
        }

        _pageTreeHoldOpen = true;
        try
        {
            SetExpandedFolders(folders);
        }
        finally
        {
            _pageTreeHoldOpen = false;
        }

        CollapseToActivePage();
    }

    private void MarkShownPage()
    {
        var tab = SelectedSheetTab();
        var pageId = tab is null ? LastPage.ShownPageId : tab.PageId ?? "";
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        _shownHighlightPage = LastPage.ShownPageId;
        var node = pageId.Length == 0 ? null : FindPage(roots, pageId);
        _pageTreeHoldOpen = true;
        try
        {
            if (node is null)
            {
                ClearMarked(roots, null);
                _pageTreeAnchor = null;
                return;
            }

            SelectOnly(node);
            PageTree.UpdateLayout();
            // Selecting the TreeView item expands collapsed ancestors. The row mark is already set.
            if (!AncestorsExpanded(node))
                return;

            var item = ContainerOf(PageTree, node);
            if (item is not null)
                item.IsSelected = true;
        }
        finally
        {
            _pageTreeHoldOpen = false;
        }
    }

    private bool AncestorsExpanded(PageTreeNode node)
    {
        var parent = node.Parent;
        while (parent is not null)
        {
            var item = ContainerOf(PageTree, parent);
            if (item is null || !item.IsExpanded)
                return false;

            parent = parent.Parent;
        }

        return true;
    }

    private HashSet<string> ExpandedFolderIds()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode>)
            return ids;

        PageTree.UpdateLayout();
        CollectExpandedFolders(PageTree, ids);
        return ids;
    }

    private static void CollectExpandedFolders(ItemsControl parent, HashSet<string> ids)
    {
        parent.UpdateLayout();
        foreach (var item in parent.Items)
        {
            if (item is not PageTreeNode node || !node.IsFolder || node.Id.Length == 0)
                continue;

            if (parent.ItemContainerGenerator.ContainerFromItem(item) is not TreeViewItem container)
                continue;

            if (container.IsExpanded)
                ids.Add(node.Id);

            CollectExpandedFolders(container, ids);
        }
    }

    private void SetExpandedFolders(HashSet<string> expanded)
    {
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode>)
            return;

        PageTree.UpdateLayout();
        ApplyExpandedFolders(PageTree, expanded);
    }

    private static void ApplyExpandedFolders(ItemsControl parent, HashSet<string> expanded)
    {
        parent.UpdateLayout();
        foreach (var item in parent.Items)
        {
            if (item is not PageTreeNode node || !node.IsFolder)
                continue;

            if (parent.ItemContainerGenerator.ContainerFromItem(item) is not TreeViewItem container)
                continue;

            var open = node.Id.Length > 0 && expanded.Contains(node.Id);
            if (!container.IsExpanded)
            {
                container.IsExpanded = true;
                container.UpdateLayout();
            }

            ApplyExpandedFolders(container, expanded);
            if (container.IsExpanded != open)
                container.IsExpanded = open;
        }
    }

    private sealed partial class SheetTab
    {
        // Null until this tab is left. An empty set means every folder was collapsed.
        public HashSet<string>? ExpandedFolders { get; set; }
    }
}
