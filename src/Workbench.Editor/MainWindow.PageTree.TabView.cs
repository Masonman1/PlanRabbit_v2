using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private int _openTabWriteLock;

    private bool _openTabsRestoring;

    private bool _pageTreeToggleHooked;

    private void EnsurePageTreeToggleHook()
    {
        if (_pageTreeToggleHooked)
            return;

        _pageTreeToggleHooked = true;
        PageTree.AddHandler(TreeViewItem.ExpandedEvent, new RoutedEventHandler(PageTreeFolderToggled), true);
        PageTree.AddHandler(TreeViewItem.CollapsedEvent, new RoutedEventHandler(PageTreeFolderToggled), true);
    }

    private void PageTreeFolderToggled(object sender, RoutedEventArgs e)
    {
        if (_openTabWriteLock > 0 || _openTabsRestoring || _pageTreeFilling)
            return;

        if (e.OriginalSource is not TreeViewItem)
            return;

        SaveOpenTabs();
    }

    private void ScheduleOpenTabSave()
    {
        if (_openTabsRestoring || _sheetJobChanging)
            return;

        Dispatcher.BeginInvoke(new Action(SaveOpenTabs), DispatcherPriority.Normal);
    }

    private void SaveOpenTabs()
    {
        if (_openTabsRestoring || _sheetJobChanging || !JobStore.IsOpen)
            return;

        var selected = SelectedSheetTab();
        var live = PageTree.ItemsSource is IEnumerable<PageTreeNode>;
        var tabs = new List<OpenTabRow>(_sheetTabsOpen.Count);
        for (var i = 0; i < _sheetTabsOpen.Count; i++)
        {
            var tab = _sheetTabsOpen[i];
            IEnumerable<string>? folders = ReferenceEquals(tab, selected) && live
                ? ExpandedFolderIds()
                : tab.ExpandedFolders;
            tabs.Add(new OpenTabRow
            {
                PageId = tab.PageId ?? "",
                Active = ReferenceEquals(tab, selected),
                Folders = folders is null ? Array.Empty<string>() : folders.ToArray()
            });
        }

        new OpenTab().Replace(tabs);
        LastPage.Write(LastPage.Key, selected?.PageId ?? "");
    }

    private void ReopenStoredTabs(IReadOnlyList<OpenTabRow> rows)
    {
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        _openTabsRestoring = true;
        _openTabWriteLock++;
        try
        {
            SheetTab? active = null;
            foreach (var row in rows)
            {
                var pageId = (row.PageId ?? "").Trim();
                PageTreeNode? page = null;
                if (pageId.Length > 0)
                {
                    page = FindPage(roots, pageId);
                    if (page is null)
                        continue;
                }

                var tab = AddEmptyTab();
                if (page is not null)
                    OpenListed(page);

                tab.ExpandedFolders = KeptFolders(roots, row.Folders);
                if (row.Active)
                    active = tab;
            }

            if (active is not null && _sheetTabs is not null)
            {
                _sheetTabsAdjusting = true;
                _sheetTabs.SelectedItem = active.Item;
                _sheetTabsAdjusting = false;
            }

            _highlightOpenedTab = false;
            var shown = SelectedSheetTab();
            if (shown is null)
            {
                LastPage.SetShown("");
                _pageTreePlace = "";
                return;
            }

            LastPage.SetShown(shown.PageId ?? "");
            _pageTreePlace = shown.Place ?? "";
            var folders = shown.ExpandedFolders;
            Dispatcher.BeginInvoke(
                new Action(() => ApplyActiveFolders(folders)),
                DispatcherPriority.Loaded);
        }
        finally
        {
            _openTabWriteLock--;
            _openTabsRestoring = false;
        }
    }

    private void ApplyActiveFolders(HashSet<string>? folders)
    {
        if (folders is not null)
            SetExpandedFolders(folders);

        CollapseToActivePage();
    }

    private static HashSet<string> KeptFolders(IEnumerable<PageTreeNode> roots, IReadOnlyList<string>? folders)
    {
        var kept = new HashSet<string>(StringComparer.Ordinal);
        if (folders is null)
            return kept;

        foreach (var id in folders)
        {
            if (!string.IsNullOrEmpty(id) && FindFolder(roots, id) is not null)
                kept.Add(id);
        }

        return kept;
    }

    private static PageTreeNode? FindFolder(IEnumerable<PageTreeNode> nodes, string id)
    {
        foreach (var node in nodes)
        {
            if (node.Kind == PageTreeKind.Folder && node.Id == id)
                return node;

            if (node.Children.Count == 0)
                continue;

            var found = FindFolder(node.Children, id);
            if (found is not null)
                return found;
        }

        return null;
    }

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
        var pageId = tab is null ? LastPage.ShownPage() : tab.PageId ?? "";
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        _shownHighlightPage = LastPage.ShownPage();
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
            if (item is not PageTreeNode node || node.Kind != PageTreeKind.Folder || node.Id.Length == 0)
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

        _openTabWriteLock++;
        try
        {
            PageTree.UpdateLayout();
            ApplyExpandedFolders(PageTree, expanded);
        }
        finally
        {
            _openTabWriteLock--;
        }
    }

    private static void ApplyExpandedFolders(ItemsControl parent, HashSet<string> expanded)
    {
        parent.UpdateLayout();
        foreach (var item in parent.Items)
        {
            if (item is not PageTreeNode node || node.Kind != PageTreeKind.Folder)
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
