using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    internal const double PageFaceButton = 16;

    internal const double PageFaceGap = 8;

    private bool _pageTreeFilling;

    private string _pageTreePlace = "";

    private string _pageTreeQuery = "";

    private GridLength _pagePaneWidth = new(208);

    private bool _pagePaneOpen = true;

    private readonly Dictionary<PageTreeNode, ToggleButton> _pageVisible = new();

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
            if (!string.IsNullOrEmpty(LastPage.ShownPage()))
                shown = FindPage(roots, LastPage.ShownPage());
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
        _pageTreeEdit = null;
        _pageTreeAnchor = null;
        _shownHighlightPage = "";
        _pageTreePress = null;
        _pageTreePressNode = null;
        _pageVisible.Clear();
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

    private void PageTreeSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_pageTreeFilling || _pageTreeHoldOpen)
            return;

        if (e.NewValue is not PageTreeNode node)
            return;

        if (node.Kind is PageTreeKind.Overlay or PageTreeKind.Instance)
        {
            SelectOnly(node);
            return;
        }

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
        var place = SheetPlace(page.Id, fullPath);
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

        if (node.Parent is null)
            return;

        Reveal(node.Parent, guard);
        var parentItem = ContainerOf(PageTree, node.Parent);
        if (parentItem is null || parentItem.IsExpanded)
            return;

        // A layout of the whole tree drops IsExpanded on the other folders.
        parentItem.IsExpanded = true;
        parentItem.UpdateLayout();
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
                IsFolder = false,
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

    private void PlacePageVisible(Border row)
    {
        if (row.DataContext is not PageTreeNode node
            || node.Kind != PageTreeKind.Page
            || node.IsFolder
            || node.Id.Length == 0)
            return;

        var right = NamedChild<StackPanel>(row, "NodeRight");
        var label = NamedChild<TextBlock>(row, "NodeLabel");
        if (right is null || label?.Parent is not Grid nameCell)
            return;

        EnsurePageSheet(nameCell);
        Grid.SetIsSharedSizeScope(PageTree, true);
        var face = EnsurePageFace(right);
        EnsurePageMarkup(face);
        var toggle = EnsurePageVisible(face);
        EnsurePageScale(face);
        toggle.Tag = node;
        _pageVisible[node] = toggle;
        ShowPageVisible(node, toggle);
    }

    private static void EnsurePageSheet(Grid nameCell)
    {
        foreach (var child in nameCell.Children)
        {
            if (child is Image image && image.Name == "PageSheet")
                return;
        }

        nameCell.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        nameCell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        foreach (UIElement child in nameCell.Children)
            Grid.SetColumn(child, 1);

        var badge = ListRowFormat.Icon("PageSheet16.png");
        badge.Name = "PageSheet";
        badge.Margin = new Thickness(0, 0, 4, 0);
        badge.HorizontalAlignment = HorizontalAlignment.Left;
        badge.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(badge, 0);
        nameCell.Children.Add(badge);
    }

    private static Grid EnsurePageFace(StackPanel right)
    {
        foreach (var child in right.Children)
        {
            if (child is Grid face && face.Name == "PageFace")
                return face;
        }

        var grid = new Grid
        {
            Name = "PageFace",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        grid.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(PageFaceGap + PageFaceButton)
        });
        grid.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(PageFaceGap + PageFaceButton)
        });
        grid.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(PageFaceGap + PageFaceButton)
        });
        right.Children.Add(grid);
        return grid;
    }

    private ToggleButton EnsurePageMarkup(Grid face)
    {
        foreach (var child in face.Children)
        {
            if (child is ToggleButton markup && markup.Name == "PageMarkup")
                return markup;
        }

        var toggle = PageFaceToggle("PageMarkup");
        toggle.IsChecked = false;
        toggle.HorizontalAlignment = HorizontalAlignment.Center;
        toggle.VerticalAlignment = VerticalAlignment.Center;
        toggle.PreviewMouseLeftButtonDown += PageMarkupDown;
        toggle.Click += PageMarkupClick;
        Grid.SetColumn(toggle, 0);
        face.Children.Add(toggle);
        return toggle;
    }

    private ToggleButton EnsurePageVisible(Grid face)
    {
        foreach (var child in face.Children)
        {
            if (child is ToggleButton button && button.Name == "PageVisible")
                return button;
        }

        var toggle = PageFaceToggle("PageVisible");
        toggle.HorizontalAlignment = HorizontalAlignment.Center;
        toggle.VerticalAlignment = VerticalAlignment.Center;
        toggle.PreviewMouseLeftButtonDown += PageVisibleDown;
        toggle.Click += PageVisibleClick;
        Grid.SetColumn(toggle, 1);
        face.Children.Add(toggle);
        return toggle;
    }

    private static Image EnsurePageScale(Grid face)
    {
        foreach (var child in face.Children)
        {
            if (child is Image scale && scale.Name == "PageScale")
                return scale;
        }

        var badge = ListRowFormat.Icon("Scaled16.png");
        badge.Name = "PageScale";
        badge.Margin = new Thickness(0);
        badge.HorizontalAlignment = HorizontalAlignment.Center;
        badge.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(badge, 2);
        face.Children.Add(badge);
        return badge;
    }

    private static ToggleButton PageFaceToggle(string name)
    {
        return new ToggleButton
        {
            Name = name,
            Width = PageFaceButton,
            Height = PageFaceButton,
            MinWidth = 0,
            MinHeight = 0,
            Margin = new Thickness(0),
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            BorderBrush = Brushes.Transparent,
            Background = Brushes.Transparent,
            Style = ListRowFormat.IconToggle,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    private void PageVisibleDown(object sender, MouseButtonEventArgs e)
    {
        _pageTreePress = null;
        _pageTreePressNode = null;
        if (sender is not ToggleButton toggle || toggle.Tag is not PageTreeNode page)
            return;

        var shownId = LastPage.ShownPage();
        if (shownId.Length == 0 || string.Equals(page.Id, shownId, StringComparison.Ordinal))
            return;

        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        var shown = FindPage(roots, shownId);
        if (shown is null)
            return;

        SelectOnly(shown);
    }

    private void PageVisibleClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton toggle || toggle.Tag is not PageTreeNode page)
            return;

        e.Handled = true;
        if (page.Kind != PageTreeKind.Page || page.IsFolder || page.Id.Length == 0 || _pageTreeEdit is not null)
        {
            ShowPageVisible(page, toggle);
            return;
        }

        var visible = !AnyPageChildVisible(page);
        string? failed = null;
        try
        {
            SavePageInstances(page.Id, visible);
        }
        catch (Exception error)
        {
            failed = error.Message;
        }

        if (failed is null)
        {
            try
            {
                SavePageOverlays(page.Id, visible);
            }
            catch (Exception error)
            {
                failed = error.Message;
            }
        }

        ApplyPageChildren(page.Id);
        if (failed is null)
            return;

        MessageBox.Show(this, failed, "Page", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void PageMarkupDown(object sender, MouseButtonEventArgs e)
    {
        _pageTreePress = null;
        _pageTreePressNode = null;
    }

    private void PageMarkupClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton toggle)
            return;

        e.Handled = true;
        toggle.IsChecked = false;
        ShowPageMarkup(toggle);
    }

    private void ApplyPageChildren(string pageId)
    {
        ApplyPageInstances(pageId);
        ApplyPageOverlays(pageId);
        ShowPageVisibleButtons();
    }

    private void ShowPageVisibleButtons()
    {
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        ShowPageVisibleButtons(roots);
    }

    private void ShowPageVisibleButtons(IEnumerable<PageTreeNode> nodes)
    {
        foreach (var node in nodes)
        {
            if (node.Kind == PageTreeKind.Page && _pageVisible.TryGetValue(node, out var toggle))
                ShowPageVisible(node, toggle);

            if (node.Children.Count > 0)
                ShowPageVisibleButtons(node.Children);
        }
    }

    internal void ShowPageVisible(string pageId)
    {
        if (pageId.Length == 0 || PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        var page = FindPage(roots, pageId);
        if (page is null || page.Kind != PageTreeKind.Page || !_pageVisible.TryGetValue(page, out var toggle))
            return;

        ShowPageVisible(page, toggle);
    }

    private void ShowPageVisible(PageTreeNode page, ToggleButton toggle)
    {
        var shown = PageChildrenShown(page);
        if (toggle.IsChecked != shown)
            toggle.IsChecked = shown;

        ApplyPageFace(toggle, shown ? "Page_Visibility16.png" : "Converted16_Off.png");

        var show = page.Children.Count > 0;
        var visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (toggle.Visibility != visibility)
            toggle.Visibility = visibility;

        if (toggle.Parent is not Panel panel)
            return;

        foreach (var child in panel.Children)
        {
            if (child is ToggleButton markup && markup.Name == "PageMarkup")
                ShowPageMarkup(markup);
            else if (child is Image scale && scale.Name == "PageScale")
                ShowPageScale(page, scale);
        }
    }

    private static void ShowPageMarkup(ToggleButton markup)
    {
        var file = markup.IsChecked == true ? "Markup16.png" : "Markup16_Off.png";
        ApplyPageFace(markup, file);
        if (markup.Visibility != Visibility.Collapsed)
            markup.Visibility = Visibility.Collapsed;
    }

    private static void ShowPageScale(PageTreeNode page, Image scale)
    {
        var visibility = PageRowScaled(page.Id) ? Visibility.Visible : Visibility.Collapsed;
        if (scale.Visibility != visibility)
            scale.Visibility = visibility;
    }

    private static bool PageRowScaled(string pageId)
    {
        try
        {
            return new PageStore().TryScale(pageId, out _, out _);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return false;
        }
    }

    private static void ApplyPageFace(ToggleButton toggle, string file)
    {
        if (toggle.Content is Image image)
            ListRowFormat.UseIcon(image, file);
        else
            toggle.Content = ListRowFormat.Icon(file);
    }

    private bool AnyPageChildVisible(PageTreeNode page)
    {
        foreach (var pair in _overlayNodes)
        {
            if (!ReferenceEquals(pair.Key.Parent, page))
                continue;

            if (pair.Value.Visible)
                return true;
        }

        foreach (var pair in _instanceNodes)
        {
            if (!string.Equals(pair.Value.PageId, page.Id, StringComparison.Ordinal))
                continue;

            if (pair.Value.Instance is not GeometryInstance instance || !OnInstancePage(instance, page.Id))
                continue;

            if (pair.Value.Visible)
                return true;
        }

        return false;
    }

    private bool PageChildrenShown(PageTreeNode page)
    {
        foreach (var pair in _overlayNodes)
        {
            if (!ReferenceEquals(pair.Key.Parent, page))
                continue;

            if (!pair.Value.Visible)
                return false;
        }

        foreach (var pair in _instanceNodes)
        {
            if (!string.Equals(pair.Value.PageId, page.Id, StringComparison.Ordinal))
                continue;

            if (pair.Value.Instance is not GeometryInstance instance || !OnInstancePage(instance, page.Id))
                continue;

            if (!pair.Value.Visible)
                return false;
        }

        return true;
    }

    private void PagePaneCollapseClick(object sender, RoutedEventArgs e)
    {
        if (_pagePaneOpen)
        {
            _pagePaneWidth = PagePaneColumn.Width;
            PagePane.Visibility = Visibility.Collapsed;
            PagePaneSplitter.Visibility = Visibility.Collapsed;
            PagePaneColumn.Width = GridLength.Auto;
            _pagePaneOpen = false;
            return;
        }

        PagePaneColumn.Width = _pagePaneWidth;
        PagePane.Visibility = Visibility.Visible;
        PagePaneSplitter.Visibility = Visibility.Visible;
        _pagePaneOpen = true;
    }

    private void PageTreeSearchChanged(object sender, TextChangedEventArgs e)
    {
        _pageTreeQuery = PageTreeSearch.Text ?? "";
        ApplyPageTreeQuery();
    }

    private void PageTreeSearchClear(object sender, RoutedEventArgs e)
    {
        PageTreeSearch.Text = "";
    }

    private void NewWindowClick(object sender, RoutedEventArgs e)
    {
        if (PageTree.SelectedItem is PageTreeNode node)
            OpenPageInWindow(node);
    }

    private void ApplyPageTreeQuery()
    {
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        var filling = _pageTreeFilling;
        _pageTreeFilling = true;
        try
        {
            foreach (var node in roots)
                ApplyPageTreeQuery(node);
        }
        finally
        {
            _pageTreeFilling = filling;
        }
    }

    private bool ApplyPageTreeQuery(PageTreeNode node)
    {
        var descendant = false;
        foreach (var child in node.Children)
        {
            if (ApplyPageTreeQuery(child))
                descendant = true;
        }

        var shown = _pageTreeQuery.Length == 0
            || node.Name.Contains(_pageTreeQuery, StringComparison.OrdinalIgnoreCase)
            || descendant;
        node.SearchShown = shown;
        return shown;
    }
}

public enum PageTreeKind
{
    Page,
    Folder,
    Overlay,
    Instance
}

public sealed class PageTreeNode : INotifyPropertyChanged
{
    private string _name = "";

    private string _editText = "";

    private bool _isEditing;

    private bool _isSelected;

    private bool _searchShown = true;

    private bool _isFolder;

    private PageTreeKind _kind = PageTreeKind.Page;

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsFolder
    {
        get => _isFolder;
        init
        {
            _isFolder = value;
            // Kind later in the same initializer replaces this.
            if (value)
                _kind = PageTreeKind.Folder;
        }
    }

    public PageTreeKind Kind
    {
        get => _kind;
        init => _kind = value;
    }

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

    public bool SearchShown
    {
        get => _searchShown;
        set
        {
            if (_searchShown == value)
                return;

            _searchShown = value;
            OnChanged(nameof(SearchShown));
        }
    }

    private void OnChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
