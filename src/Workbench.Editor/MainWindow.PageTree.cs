using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _pageTreeFilling;

    private string _pageTreePlace = "";

    private PageTreeNode? _pageTreeEdit;

    public void LoadPagePane()
    {
        _pageTreeEdit = null;
        var roots = BuildPageTree();
        PageTreeNode? shown = null;
        if (!string.IsNullOrEmpty(LastPage.ShownPageId))
            shown = FindPage(roots, LastPage.ShownPageId);

        _pageTreeFilling = true;
        PageTree.ItemsSource = roots;
        if (shown is not null)
            SelectPageNode(shown);

        _pageTreeFilling = false;
        if (shown is not null)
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
        _pageTreeFilling = true;
        _pageTreeEdit = null;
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
    }

    private void NewFolderClick(object sender, RoutedEventArgs e)
    {
        PageTreeNode? parent = null;
        if (PageTree.SelectedItem is PageTreeNode selected
            && selected.IsFolder
            && !selected.IsPending)
        {
            parent = selected;
        }

        BeginNewFolder(parent);
    }

    private void ExpandFoldersClick(object sender, RoutedEventArgs e)
    {
        PageTree.UpdateLayout();
        ExpandAll(PageTree);
    }

    private void CollapseFoldersClick(object sender, RoutedEventArgs e)
    {
        PageTree.UpdateLayout();
        CollapseAll(PageTree);
    }

    private void PageTreeSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_pageTreeFilling)
            return;

        if (e.NewValue is not PageTreeNode node || node.IsFolder || node.IsPending)
            return;

        if (string.IsNullOrEmpty(node.Id))
            return;

        LastPage.SetShown(node.Id);
        OpenListed(node);
        ReloadInstanceLists();
    }

    private void PageTreeRightClick(object sender, MouseButtonEventArgs e)
    {
        var item = HitFolder(e.OriginalSource as DependencyObject);
        if (item?.DataContext is not PageTreeNode node || !node.IsFolder)
            return;

        item.IsSelected = true;
        var add = new MenuItem { Header = "New Folder" };
        add.Click += (_, _) => BeginNewFolder(node);
        var rename = new MenuItem { Header = "Rename" };
        rename.Click += (_, _) => BeginRename(node);
        var menu = new ContextMenu { PlacementTarget = item };
        menu.Items.Add(add);
        menu.Items.Add(rename);
        menu.IsOpen = true;
        e.Handled = true;
    }

    private void PageTreeEditVisible(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBox box || !box.IsVisible)
            return;

        box.Focus();
        box.SelectAll();
    }

    private void PageTreeEditKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box || box.DataContext is not PageTreeNode node)
            return;

        if (e.Key != Key.Enter && e.Key != Key.Escape)
            return;

        e.Handled = true;
        node.EditText = box.Text ?? "";
        if (e.Key == Key.Escape)
            CancelEdit(node);
        else
            CommitEdit(node);
    }

    private void BeginNewFolder(PageTreeNode? parent)
    {
        if (_pageTreeEdit is not null || !JobStore.IsOpen)
            return;

        if (PageTree.ItemsSource is not ObservableCollection<PageTreeNode> roots)
            return;

        if (parent is not null && (!parent.IsFolder || parent.IsPending || parent.Id.Length == 0))
            return;

        var node = new PageTreeNode
        {
            IsFolder = true,
            IsPending = true,
            Parent = parent,
            ParentId = parent?.Id ?? "",
            IsEditing = true,
            EditText = ""
        };
        if (parent is not null)
        {
            Reveal(parent);
            var parentItem = ContainerOf(PageTree, parent);
            if (parentItem is not null)
            {
                parentItem.IsExpanded = true;
                parentItem.UpdateLayout();
            }
        }

        var siblings = parent?.Children ?? roots;
        siblings.Insert(FolderInsertIndex(siblings), node);
        _pageTreeEdit = node;
        PageTree.UpdateLayout();
        ArmEditor(node);
    }

    private void BeginRename(PageTreeNode node)
    {
        if (!node.IsFolder)
            return;

        if (_pageTreeEdit is not null && !ReferenceEquals(_pageTreeEdit, node))
            return;

        if (!node.IsPending)
            node.EditText = node.Name;

        node.IsEditing = true;
        _pageTreeEdit = node;
        PageTree.UpdateLayout();
        ArmEditor(node);
    }

    private void CommitEdit(PageTreeNode node)
    {
        if (!node.IsFolder || !node.IsEditing)
            return;

        var name = (node.EditText ?? "").Trim();
        if (name.Length == 0)
            return;

        try
        {
            if (node.IsPending)
            {
                node.Id = new PageGroup().Add(name, node.ParentId);
                node.IsPending = false;
            }
            else
            {
                new PageGroup().Save(node.Id, name, node.ParentId);
            }
        }
        catch (Exception)
        {
            return;
        }

        node.Name = name;
        node.IsEditing = false;
        if (ReferenceEquals(_pageTreeEdit, node))
            _pageTreeEdit = null;
    }

    private void CancelEdit(PageTreeNode node)
    {
        if (node.IsPending)
            RemoveNode(node);
        else
        {
            node.EditText = node.Name;
            node.IsEditing = false;
        }

        if (ReferenceEquals(_pageTreeEdit, node))
            _pageTreeEdit = null;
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
        if (place is null || place == _pageTreePlace)
            return;

        _pageTreePlace = place;
        Sheet.OpenPage(page.Id, fullPath);
    }

    private void ArmEditor(PageTreeNode node)
    {
        FocusEditor(node);
        Dispatcher.BeginInvoke(new Action(() => FocusEditor(node)), DispatcherPriority.Loaded);
    }

    private void FocusEditor(PageTreeNode node)
    {
        Reveal(node);
        var item = ContainerOf(PageTree, node);
        if (item is null)
            return;

        item.IsSelected = true;
        item.BringIntoView();
        var box = EditorBox(item);
        if (box is null || !box.IsVisible)
            return;

        box.Focus();
        box.SelectAll();
    }

    private void Reveal(PageTreeNode node)
    {
        Reveal(node, new HashSet<PageTreeNode>());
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

    private static TreeViewItem? HitFolder(DependencyObject? start)
    {
        var current = start;
        while (current is not null)
        {
            if (current is TreeViewItem item)
                return item;

            if (current is Visual)
                current = VisualTreeHelper.GetParent(current);
            else
                current = LogicalTreeHelper.GetParent(current);
        }

        return null;
    }

    private static TextBox? EditorBox(DependencyObject parent)
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is TreeViewItem)
                continue;

            if (child is TextBox box)
                return box;

            var nested = EditorBox(child);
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

    private void OnChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
