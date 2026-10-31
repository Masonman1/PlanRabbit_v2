using System.Windows.Input;

namespace Workbench.Editor;

public partial class MainWindow
{
    private PageTreeNode? _pageTreeAnchor;

    private bool _pageTreeHoldOpen;

    private void PageTreeClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        var node = _pageTreePressNode;
        var control = _pageTreePressControl;
        var shift = _pageTreePressShift;
        var dragged = _pageTreeDragged;
        _pageTreePress = null;
        _pageTreePressNode = null;
        _pageTreeDragged = false;
        if (dragged || node is null || _pageTreeEdit is not null)
            return;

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

    private void SelectOnly(PageTreeNode node)
    {
        if (PageTree.ItemsSource is IEnumerable<PageTreeNode> roots)
            ClearMarked(roots, node);

        node.IsSelected = true;
        _pageTreeAnchor = node;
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
        var item = ContainerOf(PageTree, node);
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
        if (!node.IsFolder || node.Children.Count == 0)
            return;

        var item = ContainerOf(PageTree, node);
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
}
