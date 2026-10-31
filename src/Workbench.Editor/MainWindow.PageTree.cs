using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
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

    private Point? _pageTreePress;

    private PageTreeNode? _pageTreePressNode;

    private PageTreeDrag? _pageTreeDrag;

    private PageTreeDragAdorner? _pageTreeMark;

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

    private void PageTreeDragArm(object sender, MouseButtonEventArgs e)
    {
        _pageTreePress = null;
        _pageTreePressNode = null;
        if (e.ChangedButton != MouseButton.Left || _pageTreeEdit is not null)
            return;

        if (InEditor(e.OriginalSource as DependencyObject) || OnExpander(e.OriginalSource as DependencyObject))
            return;

        var item = HitFolder(e.OriginalSource as DependencyObject);
        if (item?.DataContext is not PageTreeNode node || node.IsPending || node.Id.Length == 0)
            return;

        if (node.IsFolder && node.Name.Trim().Length == 0)
            return;

        _pageTreePress = e.GetPosition(PageTree);
        _pageTreePressNode = node;
    }

    private void PageTreeDragStart(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _pageTreePress is null || _pageTreePressNode is null)
            return;

        var point = e.GetPosition(PageTree);
        var start = _pageTreePress.Value;
        if (Math.Abs(point.X - start.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(point.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        var nodes = DragNodes(_pageTreePressNode);
        _pageTreePress = null;
        _pageTreePressNode = null;
        if (nodes.Count == 0)
            return;

        _pageTreeDrag = new PageTreeDrag(nodes);
        try
        {
            DragDrop.DoDragDrop(PageTree, nodes[0].Id, DragDropEffects.Move);
        }
        finally
        {
            _pageTreeDrag = null;
            ClearDragMark();
        }
    }

    private void PageTreeDragOver(object sender, DragEventArgs e)
    {
        var drop = _pageTreeDrag is null ? null : DropAt(e.GetPosition(PageTree));
        var allowed = _pageTreeDrag is not null
            && drop is not null
            && CanDrop(_pageTreeDrag, drop)
            && (e.AllowedEffects & DragDropEffects.Move) != 0;
        e.Effects = allowed ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
        if (allowed && drop is not null)
            ShowDragMark(drop);
        else
            ClearDragMark();
    }

    private void PageTreeDragLeave(object sender, DragEventArgs e)
    {
        var point = e.GetPosition(PageTree);
        if (point.X >= 0
            && point.Y >= 0
            && point.X <= PageTree.ActualWidth
            && point.Y <= PageTree.ActualHeight)
            return;

        ClearDragMark();
    }

    private void PageTreeDrop(object sender, DragEventArgs e)
    {
        var drag = _pageTreeDrag;
        var drop = drag is null ? null : DropAt(e.GetPosition(PageTree));
        ClearDragMark();
        e.Handled = true;
        if (drag is null || drop is null || !CanDrop(drag, drop))
            return;

        foreach (var node in drag.Nodes)
            MoveDragged(node, drop.Parent);
    }

    private static List<PageTreeNode> DragNodes(PageTreeNode node)
    {
        return new List<PageTreeNode> { node };
    }

    private void MoveDragged(PageTreeNode node, PageTreeNode? parent)
    {
        if (SamePlace(node, parent))
            return;

        if (node.IsFolder)
        {
            if (node.Name.Trim().Length == 0)
                return;

            if (parent is not null && LandsInside(node, parent))
                return;
        }

        try
        {
            if (node.IsFolder)
                new PageGroup().Save(node.Id, node.Name, parent?.Id ?? "");
            else if (parent is null)
                new PageGroup().ClearPage(node.Id);
            else
                new PageGroup().MovePage(node.Id, parent.Id);
        }
        catch (Exception)
        {
            return;
        }

        _pageTreeFilling = true;
        PlaceMoved(node, parent);
        _pageTreeFilling = false;
    }

    private PageDrop DropAt(Point point)
    {
        var hit = VisualTreeHelper.HitTest(PageTree, point);
        var item = hit is null ? null : HitFolder(hit.VisualHit);
        if (item?.DataContext is not PageTreeNode node)
            return RootDrop();

        var origin = item.TranslatePoint(new Point(0, 0), PageTree);
        var row = RowHeight(item);
        var localY = point.Y - origin.Y;
        if (localY < 0)
            return RootDrop();

        if (node.IsFolder && !node.IsPending && node.Id.Length > 0 && (localY > row || InFolderBody(localY, row)))
        {
            return new PageDrop
            {
                Parent = node,
                IntoFolder = true,
                Row = item
            };
        }

        if (localY > row)
            return RootDrop();

        var lineY = localY < row / 2 ? origin.Y : origin.Y + row;
        return new PageDrop
        {
            Parent = node.Parent,
            IntoFolder = false,
            MarkX = origin.X,
            MarkY = lineY
        };
    }

    private PageDrop RootDrop()
    {
        var x = 4.0;
        var y = 4.0;
        if (PageTree.Items.Count > 0
            && PageTree.ItemContainerGenerator.ContainerFromIndex(0) is TreeViewItem first)
        {
            var origin = first.TranslatePoint(new Point(0, 0), PageTree);
            x = origin.X;
            y = origin.Y;
        }

        TreeViewItem? last = null;
        for (var i = PageTree.Items.Count - 1; i >= 0; i--)
        {
            if (PageTree.ItemContainerGenerator.ContainerFromIndex(i) is TreeViewItem item)
            {
                last = item;
                break;
            }
        }

        if (last is not null)
        {
            var origin = last.TranslatePoint(new Point(0, 0), PageTree);
            y = origin.Y + last.ActualHeight;
        }

        return new PageDrop
        {
            Parent = null,
            IntoFolder = false,
            MarkX = x,
            MarkY = y
        };
    }

    private static bool CanDrop(PageTreeDrag drag, PageDrop drop)
    {
        if (drag.Nodes.Count == 0)
            return false;

        var parent = drop.Parent;
        if (parent is not null && (!parent.IsFolder || parent.IsPending || parent.Id.Length == 0))
            return false;

        foreach (var node in drag.Nodes)
        {
            if (node.IsPending || node.Id.Length == 0)
                return false;

            if (!node.IsFolder)
                continue;

            if (node.Name.Trim().Length == 0)
                return false;

            if (parent is not null && LandsInside(node, parent))
                return false;
        }

        return true;
    }

    private void ShowDragMark(PageDrop drop)
    {
        var layer = AdornerLayer.GetAdornerLayer(PageTree);
        if (layer is null)
            return;

        if (_pageTreeMark is null)
        {
            _pageTreeMark = new PageTreeDragAdorner(PageTree);
            layer.Add(_pageTreeMark);
        }

        if (drop.IntoFolder && drop.Row is not null)
        {
            var origin = drop.Row.TranslatePoint(new Point(0, 0), PageTree);
            var row = RowHeight(drop.Row);
            var levelX = ChildLevelX(drop.Row);
            _pageTreeMark.Show(
                new Rect(origin.X, origin.Y, drop.Row.ActualWidth, row),
                levelX,
                origin.Y + row,
                PageTree.ActualWidth - 2);
            return;
        }

        _pageTreeMark.Show(null, drop.MarkX, drop.MarkY, PageTree.ActualWidth - 2);
    }

    private double ChildLevelX(TreeViewItem item)
    {
        if (item.Items.Count > 0
            && item.ItemContainerGenerator.ContainerFromIndex(0) is TreeViewItem child)
            return child.TranslatePoint(new Point(0, 0), PageTree).X;

        var header = HeaderOf(item);
        if (header is not null)
            return header.TranslatePoint(new Point(0, 0), PageTree).X;

        return item.TranslatePoint(new Point(0, 0), PageTree).X;
    }

    private void ClearDragMark()
    {
        if (_pageTreeMark is null)
            return;

        var layer = AdornerLayer.GetAdornerLayer(PageTree);
        layer?.Remove(_pageTreeMark);
        _pageTreeMark = null;
    }

    private void PlaceMoved(PageTreeNode node, PageTreeNode? parent)
    {
        if (parent is not null && LandsInside(node, parent))
            return;

        RemoveNode(node);
        node.Parent = parent;
        node.ParentId = parent?.Id ?? "";
        var siblings = parent is null ? Roots() : parent.Children;
        if (siblings is null)
            return;

        var index = node.IsFolder ? FolderInsertIndex(siblings) : siblings.Count;
        if (index > siblings.Count)
            index = siblings.Count;

        siblings.Insert(index, node);
        if (parent is null)
            return;

        Reveal(parent);
        var item = ContainerOf(PageTree, parent);
        if (item is null)
            return;

        item.IsExpanded = true;
        item.UpdateLayout();
        var moved = ContainerOf(PageTree, node);
        moved?.BringIntoView();
    }

    private ObservableCollection<PageTreeNode>? Roots()
    {
        return PageTree.ItemsSource as ObservableCollection<PageTreeNode>;
    }

    private static bool SamePlace(PageTreeNode node, PageTreeNode? parent)
    {
        if (parent is null)
            return node.Parent is null;

        return node.Parent is not null && node.Parent.Id == parent.Id;
    }

    private static bool LandsInside(PageTreeNode folder, PageTreeNode target)
    {
        var guard = new HashSet<PageTreeNode>();
        var current = target;
        while (current is not null && guard.Add(current))
        {
            if (ReferenceEquals(current, folder))
                return true;

            current = current.Parent;
        }

        return false;
    }

    private static bool InEditor(DependencyObject? start)
    {
        var current = start;
        while (current is not null && current is not TreeViewItem)
        {
            if (current is TextBox)
                return true;

            current = NextVisual(current);
        }

        return false;
    }

    private static bool OnExpander(DependencyObject? start)
    {
        var current = start;
        while (current is not null && current is not TreeViewItem)
        {
            if (current is System.Windows.Controls.Primitives.ToggleButton)
                return true;

            current = NextVisual(current);
        }

        return false;
    }

    private static DependencyObject? NextVisual(DependencyObject current)
    {
        if (current is Visual)
            return VisualTreeHelper.GetParent(current);

        return LogicalTreeHelper.GetParent(current);
    }

    private static bool InFolderBody(double localY, double row)
    {
        if (row <= 8)
            return true;

        var edge = Math.Max(3, row * 0.25);
        return localY > edge && localY < row - edge;
    }

    private static double RowHeight(TreeViewItem item)
    {
        var header = HeaderOf(item);
        if (header is not null && header.ActualHeight > 1)
            return header.ActualHeight;

        return item.ActualHeight;
    }

    private static FrameworkElement? HeaderOf(TreeViewItem item)
    {
        return HeaderOf(item, item);
    }

    private static ContentPresenter? HeaderOf(DependencyObject parent, TreeViewItem owner)
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is TreeViewItem)
                continue;

            if (child is ContentPresenter presenter && ReferenceEquals(presenter.Content, owner.DataContext))
                return presenter;

            var nested = HeaderOf(child, owner);
            if (nested is not null)
                return nested;
        }

        return null;
    }

    private sealed class PageTreeDrag
    {
        public PageTreeDrag(IReadOnlyList<PageTreeNode> nodes)
        {
            Nodes = nodes;
        }

        public IReadOnlyList<PageTreeNode> Nodes { get; }
    }

    private sealed class PageDrop
    {
        public PageTreeNode? Parent { get; init; }

        public bool IntoFolder { get; init; }

        public TreeViewItem? Row { get; init; }

        public double MarkX { get; init; }

        public double MarkY { get; init; }
    }

    private sealed class PageTreeDragAdorner : Adorner
    {
        private Rect _highlight;

        private bool _showHighlight;

        private double _markX;

        private double _markY;

        private double _markRight;

        private bool _showMark;

        public PageTreeDragAdorner(UIElement adorned)
            : base(adorned)
        {
            IsHitTestVisible = false;
        }

        public void Show(Rect? folder, double x, double y, double right)
        {
            _showHighlight = folder is Rect;
            if (folder is Rect rect)
                _highlight = rect;

            _showMark = true;
            _markX = x;
            _markY = y;
            _markRight = right;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext context)
        {
            var brush = SystemColors.HighlightBrush;
            if (_showHighlight && _highlight.Width > 0 && _highlight.Height > 0)
            {
                var fill = new SolidColorBrush(SystemColors.HighlightColor) { Opacity = 0.35 };
                context.DrawRectangle(fill, new Pen(brush, 1), _highlight);
            }

            if (!_showMark)
                return;

            var pen = new Pen(brush, 2);
            var x = Math.Max(0, _markX);
            var right = Math.Max(x + 16, _markRight);
            context.DrawLine(pen, new Point(x, _markY), new Point(right, _markY));
            context.DrawLine(pen, new Point(x, _markY - 4), new Point(x, _markY + 4));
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
