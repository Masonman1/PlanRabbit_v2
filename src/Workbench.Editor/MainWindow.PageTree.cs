using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _pageTreeFilling;

    private string _pageTreePlace = "";

    public void LoadPagePane()
    {
        SyncSheetJob();
        _pageTreeEdit = null;
        _pageTreeAnchor = null;
        _shownHighlightPage = "";
        _pageTreePress = null;
        _pageTreePressNode = null;
        var roots = BuildPageTree();
        EnsurePageTreeToggleHook();
        IReadOnlyList<OpenTabRow>? stored = null;
        if (_sheetTabsOpen.Count == 0 && JobStore.IsOpen)
            stored = new OpenTab().Read();

        PageTreeNode? shown = null;
        if (stored is null || stored.Count == 0)
        {
            if (!string.IsNullOrEmpty(LastPage.ShownPageId))
                shown = FindPage(roots, LastPage.ShownPageId);
        }

        _pageTreeFilling = true;
        PageTree.ItemsSource = roots;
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
        _pageTreeEdit = null;
        _pageTreeAnchor = null;
        _shownHighlightPage = "";
        _pageTreePress = null;
        _pageTreePressNode = null;
        PageTree.ItemsSource = null;
        _pageTreeFilling = false;
        _pageTreePlace = "";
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

    private void ExpandFoldersClick(object sender, RoutedEventArgs e)
    {
        _openTabWriteLock++;
        try
        {
            PageTree.UpdateLayout();
            ExpandAll(PageTree);
        }
        finally
        {
            _openTabWriteLock--;
        }

        SaveOpenTabs();
    }

    private void CollapseFoldersClick(object sender, RoutedEventArgs e)
    {
        _openTabWriteLock++;
        try
        {
            PageTree.UpdateLayout();
            CollapseAll(PageTree);
        }
        finally
        {
            _openTabWriteLock--;
        }

        SaveOpenTabs();
    }

    private void PageTreeSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_pageTreeFilling || _pageTreeHoldOpen)
            return;

        if (e.NewValue is PageTreeNode node)
            OpenClicked(node);
    }

    private void OpenClicked(PageTreeNode node)
    {
        if (node.IsFolder || node.IsPending || string.IsNullOrEmpty(node.Id))
            return;

        var tab = SelectedSheetTab();
        if (tab is not null && tab.PageId == node.Id && tab.Frame is not null)
        {
            LastPage.SetShown(node.Id);
            SyncShownHighlight();
            return;
        }

        LastPage.SetShown(node.Id);
        SyncShownHighlight();
        OpenListed(node);
        ReloadInstanceLists();
    }

    private void SelectShownPage(string shownId)
    {
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        if (PageTree.SelectedItem is not null)
            return;

        var node = FindPage(roots, shownId);
        if (node is null)
            return;

        _pageTreeFilling = true;
        SelectPageNode(node);
        _pageTreeFilling = false;
    }

    private void OpenListed(PageTreeNode page)
    {
        var fullPath = TiffPath(page.FilePath);
        var place = FrameCache.Place(page.Id, fullPath);
        if (place is null)
            return;

        _pageTreePlace = place;
        ShowPageOnActiveTab(page.Id, page.Name, fullPath, place);
    }

    private void Reveal(PageTreeNode node)
    {
        _openTabWriteLock++;
        try
        {
            Reveal(node, new HashSet<PageTreeNode>());
        }
        finally
        {
            _openTabWriteLock--;
        }
    }

    private void Reveal(PageTreeNode node, HashSet<PageTreeNode> guard)
    {
        if (!guard.Add(node))
            return;

        if (node.Parent is not null)
        {
            Reveal(node.Parent, guard);
            var parentItem = ContainerOf(PageTree, node.Parent);
            if (parentItem is not null && !parentItem.IsExpanded)
            {
                parentItem.IsExpanded = true;
                parentItem.UpdateLayout();
            }
        }

        PageTree.UpdateLayout();
    }

    private void RemoveNode(PageTreeNode node)
    {
        if (node.Parent is not null)
            node.Parent.Children.Remove(node);
        else if (PageTree.ItemsSource is ObservableCollection<PageTreeNode> roots)
            roots.Remove(node);

        node.Parent = null;
    }

    private void SelectPageNode(PageTreeNode node)
    {
        SelectOnly(node);
        Reveal(node);
        var item = ContainerOf(PageTree, node);
        if (item is not null)
            item.IsSelected = true;
    }

    private static void ExpandAll(ItemsControl parent)
    {
        parent.UpdateLayout();
        foreach (var item in parent.Items)
        {
            if (item is not PageTreeNode node || !node.IsFolder)
                continue;

            if (parent.ItemContainerGenerator.ContainerFromItem(item) is not TreeViewItem container)
                continue;

            container.IsExpanded = true;
            container.UpdateLayout();
            ExpandAll(container);
        }
    }

    private static void CollapseAll(ItemsControl parent)
    {
        parent.UpdateLayout();
        foreach (var item in parent.Items)
        {
            if (item is not PageTreeNode node || !node.IsFolder)
                continue;

            if (parent.ItemContainerGenerator.ContainerFromItem(item) is not TreeViewItem container)
                continue;

            if (container.IsExpanded)
                CollapseAll(container);

            container.IsExpanded = false;
        }
    }

    private static int FolderInsertIndex(ObservableCollection<PageTreeNode> siblings)
    {
        var index = 0;
        while (index < siblings.Count && siblings[index].IsFolder)
            index++;

        return index;
    }

    private static ObservableCollection<PageTreeNode> BuildPageTree()
    {
        var roots = new ObservableCollection<PageTreeNode>();
        if (!JobStore.IsOpen)
            return roots;

        List<PageRenameRow> pages;
        IReadOnlyList<PageGroupRow> groups;
        IReadOnlyList<PageGroupPageRow> membership;
        try
        {
            pages = new PageStore().List()
                .OrderBy(page => page.SortOrder)
                .ThenBy(page => page.Id, StringComparer.Ordinal)
                .ToList();
            groups = new PageGroup().List();
            membership = new PageGroup().Pages();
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
                IsFolder = true,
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
                IsFolder = false,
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

    private static PageTreeNode? FindPage(IEnumerable<PageTreeNode> nodes, string id)
    {
        foreach (var node in nodes)
        {
            if (!node.IsFolder && node.Id == id)
                return node;

            if (node.Children.Count == 0)
                continue;

            var found = FindPage(node.Children, id);
            if (found is not null)
                return found;
        }

        return null;
    }

    private static TreeViewItem? ContainerOf(ItemsControl parent, PageTreeNode target)
    {
        foreach (var item in parent.Items)
        {
            if (parent.ItemContainerGenerator.ContainerFromItem(item) is not TreeViewItem container)
                continue;

            if (ReferenceEquals(item, target))
                return container;

            var nested = ContainerOf(container, target);
            if (nested is not null)
                return nested;
        }

        return null;
    }

    private static string TiffPath(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return "";

        var folder = JobStore.OpenFolder;
        if (string.IsNullOrWhiteSpace(folder))
            return "";

        try
        {
            return Path.IsPathRooted(filePath)
                ? Path.GetFullPath(filePath)
                : Path.GetFullPath(Path.Combine(folder, filePath));
        }
        catch (Exception error) when (error is ArgumentException
            or NotSupportedException
            or PathTooLongException
            or IOException)
        {
            return "";
        }
    }
}

public sealed class PageTreeNode : INotifyPropertyChanged
{
    private string _name = "";

    private string _editText = "";

    private bool _isEditing;

    private bool _isSelected;

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsFolder { get; init; }

    public bool IsPending { get; set; }

    public string Id { get; set; } = "";

    public string ParentId { get; set; } = "";

    public string FilePath { get; set; } = "";

    public PageTreeNode? Parent { get; set; }

    public ObservableCollection<PageTreeNode> Children { get; } = new();

    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
                return;

            _name = value;
            OnChanged(nameof(Name));
        }
    }

    public string EditText
    {
        get => _editText;
        set
        {
            if (_editText == value)
                return;

            _editText = value;
            OnChanged(nameof(EditText));
        }
    }

    public bool IsEditing
    {
        get => _isEditing;
        set
        {
            if (_isEditing == value)
                return;

            _isEditing = value;
            OnChanged(nameof(IsEditing));
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
                return;

            _isSelected = value;
            OnChanged(nameof(IsSelected));
        }
    }

    private void OnChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
