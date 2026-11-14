using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Workbench.Editor;

public partial class MainWindow
{
    private PageTreeNode? _pageTreeAnchor;

    private string _shownHighlightPage = "";

    private bool _pageTreeHoldOpen;

    private void PageTreeClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        var press = PageTree.TakePress();
        var control = press.Control;
        var shift = press.Shift;
        if (press.Dragged || press.Node is not PageTreeNode node || PageTree.Editing is not null)
            return;

        if (node.Kind is PageTreeKind.Overlay or PageTreeKind.Instance)
        {
            SelectOnly(node);
            ChooseTreeItem(node);
            return;
        }

        if (shift)
            SelectRange(node);
        else if (control)
            ToggleMarked(node);
        else
        {
            SelectOnly(node);
            OpenClicked(node);
            return;
        }

        ChooseTreeItem(node);
        e.Handled = true;
    }

    private void QueueTreeClick(PageTreeNode node)
    {
        PageTree.ArmClick(node);
    }

    private void SelectOnly(PageTreeNode node)
    {
        if (PageTree.ItemsSource is IEnumerable<PageTreeNode> roots)
            ClearMarked(roots, node);

        node.IsSelected = true;
        _pageTreeAnchor = node;
    }

    private void SelectInstanceChildren(string instanceId)
    {
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        ClearMarked(roots, null);
        PageTreeNode? anchor = null;
        if (instanceId.Length > 0)
        {
            foreach (var pair in _instanceNodes)
            {
                if (!string.Equals(pair.Value.InstanceId, instanceId, StringComparison.Ordinal))
                    continue;

                pair.Key.IsSelected = true;
                anchor ??= pair.Key;
            }
        }

        _pageTreeAnchor = anchor;
    }

    private void ToggleMarked(PageTreeNode node)
    {
        node.IsSelected = !node.IsSelected;
        _pageTreeAnchor = node;
    }

    private void SelectRange(PageTreeNode node)
    {
        var visible = VisibleNodes();
        var end = visible.IndexOf(node);
        var start = _pageTreeAnchor is null ? -1 : visible.IndexOf(_pageTreeAnchor);
        if (end < 0 || start < 0)
        {
            SelectOnly(node);
            return;
        }

        if (start > end)
            (start, end) = (end, start);

        if (PageTree.ItemsSource is IEnumerable<PageTreeNode> roots)
            ClearMarked(roots, null);

        for (var i = start; i <= end; i++)
            visible[i].IsSelected = true;
    }

    private void ChooseTreeItem(PageTreeNode node)
    {
        PageTree.UpdateLayout();
        var item = PageTree.ContainerOf(node);
        if (item is null || item.IsSelected)
            return;

        _pageTreeHoldOpen = true;
        try
        {
            item.IsSelected = true;
        }
        finally
        {
            _pageTreeHoldOpen = false;
        }
    }

    private List<PageTreeNode> VisibleNodes()
    {
        var list = new List<PageTreeNode>();
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return list;

        PageTree.UpdateLayout();
        foreach (var node in roots)
            AddVisible(node, list);

        return list;
    }

    private void AddVisible(PageTreeNode node, List<PageTreeNode> list)
    {
        list.Add(node);
        if (node.Kind != PageTreeKind.Folder || node.Children.Count == 0)
            return;

        var item = PageTree.ContainerOf(node);
        if (item is null || !item.IsExpanded)
            return;

        foreach (var child in node.Children)
            AddVisible(child, list);
    }

    private static void ClearMarked(IEnumerable<PageTreeNode> nodes, PageTreeNode? keep)
    {
        foreach (var node in nodes)
        {
            if (!ReferenceEquals(node, keep))
                node.IsSelected = false;

            if (node.Children.Count > 0)
                ClearMarked(node.Children, keep);
        }
    }

    internal bool PageRenameIsClosed()
    {
        return PageTree.Editing is null;
    }

    internal List<PageTreeNode> MarkedPages()
    {
        var pages = new List<PageTreeNode>();
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return pages;

        CollectMarkedPages(roots, pages);
        return pages;
    }

    internal string PageTitle(string pageId)
    {
        if (string.IsNullOrEmpty(pageId))
            return "";

        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return "";

        var node = FindPage(roots, pageId);
        return node?.Name ?? "";
    }

    internal void ClearShownPage()
    {
        _pageTreePlace = "";
        CloseAllSheetTabs(true);
        Sheet.DropPageFiles();
    }

    private static void CollectMarkedPages(IEnumerable<PageTreeNode> nodes, List<PageTreeNode> pages)
    {
        foreach (var node in nodes)
        {
            if (node.Kind != PageTreeKind.Folder && node.IsSelected && node.Id.Length > 0)
                pages.Add(node);

            if (node.Children.Count > 0)
                CollectMarkedPages(node.Children, pages);
        }
    }

    private void SyncShownHighlight()
    {
        var pageId = LastPage.ShownPage();
        if (string.Equals(pageId, _shownHighlightPage, StringComparison.Ordinal))
            return;

        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode>)
            return;

        _shownHighlightPage = pageId;
        ApplyTreeHighlight(pageId);
    }

    private void CollapseToActivePage()
    {
        var tab = SelectedSheetTab();
        var pageId = tab is null ? LastPage.ShownPage() : tab.PageId ?? "";
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode>)
            return;

        _shownHighlightPage = LastPage.ShownPage();
        ApplyTreeHighlight(pageId);
    }

    private void ApplyTreeHighlight(string pageId)
    {
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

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

            SelectPageNode(node);
        }
        finally
        {
            _pageTreeHoldOpen = false;
        }
    }

    private void PageNodeSelected(object sender, SlotNodeArgs e)
    {
        if (e.Node is PageTreeNode node)
            _pageTreeAnchor = node;
    }

    private void SelectPageNode(PageTreeNode node)
    {
        SelectOnly(node);
        Reveal(node);
        var item = PageTree.ContainerOf(node);
        if (item is not null)
            item.IsSelected = true;
    }

    private void OnInstanceRowDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        if (sender is not Border row || row.DataContext is not PageTreeNode node)
            return;

        if (node.Kind != PageTreeKind.Instance || PageTree.Editing is not null)
            return;

        if (e.OriginalSource is DependencyObject source
            && (source is Image
                || FindAncestor<Image>(source) is not null
                || source is ButtonBase
                || FindAncestor<ButtonBase>(source) is not null))
            return;

        QueueTreeClick(node);
        e.Handled = true;
        if (e.ClickCount == 2)
            EditInstanceProperties(node);
    }
}
