using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private const double OverlayClusterWidth = 112;

    private const double NodeSlotPad = 2;

    private readonly Dictionary<PageTreeNode, OverlayNodeInfo> _overlayNodes = new();

    private readonly HashSet<Border> _nodeSlotWatch = new();

    private bool _overlayTreeHooked;

    private Border? _hotPageRow;

    private void OverlayTreeLoaded(object sender, RoutedEventArgs e)
    {
        if (_overlayTreeHooked)
            return;

        _overlayTreeHooked = true;
        PageTree.PreviewMouseMove += PageTreePointerHover;
        PageTree.MouseLeave += PageTreePointerHover;
        var descriptor = DependencyPropertyDescriptor.FromProperty(ItemsControl.ItemsSourceProperty, typeof(TreeView));
        descriptor.AddValueChanged(PageTree, OnOverlayTreeSource);
        FillOverlayChildren();
    }

    private void OnOverlayTreeSource(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(FillOverlayChildren), DispatcherPriority.Loaded);
    }

    private void ShowOverlayChild(string hostPageId)
    {
        FillOverlayChildren();
        if (hostPageId.Length == 0 || PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        var host = FindPage(roots, hostPageId);
        if (host is null)
            return;

        Reveal(host);
        PageTree.UpdateLayout();
        var item = ContainerOf(PageTree, host);
        if (item is null)
            return;

        item.IsExpanded = true;
        item.UpdateLayout();
    }

    private void FillOverlayChildren()
    {
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
        {
            DetachOverlayNodes();
            return;
        }

        IReadOnlyList<PageOverlayRow> rows;
        try
        {
            rows = new PageOverlay().Listed();
        }
        catch (Exception)
        {
            return;
        }

        DetachOverlayNodes();
        var pending = new Dictionary<string, List<PageOverlayRow>>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row.Id.Length == 0 || row.HostPageId.Length == 0)
                continue;

            if (!pending.TryGetValue(row.HostPageId, out var list))
            {
                list = new List<PageOverlayRow>();
                pending[row.HostPageId] = list;
            }

            list.Add(row);
        }

        AddOverlayChildren(roots, pending);
        WatchPageNames(roots);
    }

    private void DetachOverlayNodes()
    {
        foreach (var node in _overlayNodes.Keys.ToList())
        {
            node.Parent?.Children.Remove(node);
            node.Parent = null;
        }

        _overlayNodes.Clear();
    }

    private void AddOverlayChildren(
        IEnumerable<PageTreeNode> nodes,
        Dictionary<string, List<PageOverlayRow>> pending)
    {
        foreach (var node in nodes)
        {
            if (!node.IsFolder
                && node.Id.Length > 0
                && pending.TryGetValue(node.Id, out var rows))
            {
                foreach (var row in rows)
                {
                    var child = new PageTreeNode
                    {
                        IsFolder = false,
                        Name = row.SourceTitle + " overlay",
                        Parent = node,
                        ParentId = node.Id
                    };
                    _overlayNodes[child] = new OverlayNodeInfo
                    {
                        Id = row.Id,
                        SourcePageId = row.SourcePageId,
                        Color = row.Color,
                        Visible = row.Visible
                    };
                    node.Children.Add(child);
                }
            }

            if (node.Children.Count > 0)
                AddOverlayChildren(node.Children, pending);
        }
    }

    private void WatchPageNames(IEnumerable<PageTreeNode> nodes)
    {
        foreach (var node in nodes)
        {
            if (!node.IsFolder && node.Id.Length > 0 && !_overlayNodes.ContainsKey(node))
            {
                node.PropertyChanged -= OnPageNameChanged;
                node.PropertyChanged += OnPageNameChanged;
            }

            if (node.Children.Count > 0)
                WatchPageNames(node.Children);
        }
    }

    private void OnPageNameChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PageTreeNode.Name) || sender is not PageTreeNode page)
            return;

        if (page.IsFolder || page.Id.Length == 0 || _overlayNodes.ContainsKey(page))
            return;

        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        RenameOverlaySources(roots, page.Id, page.Name + " overlay");
    }

    private void RenameOverlaySources(IEnumerable<PageTreeNode> nodes, string sourceId, string label)
    {
        foreach (var node in nodes)
        {
            if (_overlayNodes.TryGetValue(node, out var info)
                && string.Equals(info.SourcePageId, sourceId, StringComparison.Ordinal)
                && !string.Equals(node.Name, label, StringComparison.Ordinal))
                node.Name = label;

            if (node.Children.Count > 0)
                RenameOverlaySources(node.Children, sourceId, label);
        }
    }

    private void OverlayRowLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Border row)
            return;

        if (row.DataContext is not PageTreeNode)
            row.DataContextChanged += OverlayRowContext;

        ApplyPageTreeRow(row);
    }

    private void OverlayRowContext(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not Border row)
            return;

        row.DataContextChanged -= OverlayRowContext;
        ApplyPageTreeRow(row);
    }

    private void ApplyPageTreeRow(Border row)
    {
        PinPageTreeRow(row);
        WatchNodeSlot(row);
        FillOverlayRow(row);
    }

    private static void PinPageTreeRow(Border row)
    {
        row.HorizontalAlignment = HorizontalAlignment.Stretch;
        var current = VisualTreeHelper.GetParent(row);
        while (current is not null && current is not TreeViewItem)
        {
            if (current is Border band && band.Name == "Bd")
                Grid.SetColumnSpan(band, 2);

            if (current is ContentPresenter header)
                header.HorizontalAlignment = HorizontalAlignment.Stretch;

            current = VisualTreeHelper.GetParent(current);
        }

        if (current is not TreeViewItem item || VisualTreeHelper.GetChildrenCount(item) == 0)
            return;

        if (VisualTreeHelper.GetChild(item, 0) is not Grid grid)
            return;

        if (grid.ColumnDefinitions.Count >= 3)
        {
            grid.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
            grid.ColumnDefinitions[2].Width = new GridLength(0);
        }
        else if (grid.ColumnDefinitions.Count == 2)
            grid.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
    }

    private void WatchNodeSlot(Border row)
    {
        if (!_nodeSlotWatch.Add(row))
            return;

        EventHandler? align = null;
        RoutedEventHandler? unload = null;
        align = (_, _) =>
        {
            if (align is null || !AlignNodeSlot(row))
                return;

            row.LayoutUpdated -= align;
            ShowSlotButton(row);
        };
        unload = (_, _) =>
        {
            row.LayoutUpdated -= align;
            row.Unloaded -= unload;
            _nodeSlotWatch.Remove(row);
            if (!ReferenceEquals(_hotPageRow, row))
                return;

            PageTreeHover.SetIsHot(row, false);
            _hotPageRow = null;
        };
        row.Unloaded += unload;
        row.LayoutUpdated += align;
        if (AlignNodeSlot(row))
        {
            row.LayoutUpdated -= align;
            ShowSlotButton(row);
        }
    }

    private static bool AlignNodeSlot(Border row)
    {
        var slot = NamedChild<Canvas>(row, "NodeSlot");
        var item = FindAncestor<TreeViewItem>(row);
        if (slot is null || item is null || row.ActualHeight <= 0)
            return false;

        var parent = FindAncestor<TreeViewItem>(item);
        var anchor = parent ?? item;
        if (!TryExpanderColumn(anchor, out var column, out var width))
            return false;

        var left = column.TranslatePoint(new Point(0, 0), row).X;
        slot.Width = width;
        slot.Height = row.ActualHeight;
        slot.HorizontalAlignment = HorizontalAlignment.Left;
        var margin = new Thickness(left, 0, 0, 0);
        if (slot.Margin != margin)
            slot.Margin = margin;

        FitSlotButton(slot, row);
        slot.Tag = width;
        return true;
    }

    private static bool TryExpanderColumn(TreeViewItem item, out Grid column, out double width)
    {
        column = null!;
        width = 0;
        if (item.Template?.FindName("Expander", item) is not FrameworkElement expander)
            return false;

        if (expander.Parent is not Grid grid || grid.ColumnDefinitions.Count == 0)
            return false;

        width = grid.ColumnDefinitions[0].ActualWidth;
        if (width <= 0)
            return false;

        column = grid;
        return true;
    }

    private static void FitSlotButton(Canvas slot, Border row)
    {
        if (slot.Children.Count != 1 || slot.Children[0] is not Button scale)
            return;

        var width = Math.Max(0, slot.Width - NodeSlotPad * 2);
        var height = Math.Max(0, row.ActualHeight - NodeSlotPad * 2);
        scale.Width = width;
        scale.Height = height;
        Canvas.SetLeft(scale, NodeSlotPad);
        Canvas.SetTop(scale, NodeSlotPad);
    }

    private void ShowSlotButton(Border row)
    {
        var slot = NamedChild<Canvas>(row, "NodeSlot");
        if (slot is null || slot.Children.Count != 1 || slot.Children[0] is not Button scale)
            return;

        if (row.DataContext is not PageTreeNode node)
            return;

        ShowOverlayScale(scale, row, node);
    }

    private void FillOverlayRow(Border row)
    {
        var right = NamedChild<StackPanel>(row, "NodeRight");
        var cluster = NamedChild<Grid>(row, "NodeCluster");
        if (right is null || cluster is null || row.Child is not Grid || right.Children.Count > 0)
            return;

        if (row.DataContext is not PageTreeNode node || !_overlayNodes.TryGetValue(node, out var info))
            return;

        var slot = NamedChild<Canvas>(row, "NodeSlot");
        if (slot is null)
            return;

        cluster.Width = OverlayClusterWidth;
        var scale = new Button
        {
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
            Visibility = Visibility.Collapsed,
            Tag = node
        };
        scale.Click += OverlayScaleRowClick;
        slot.Children.Add(scale);
        FitSlotButton(slot, row);

        node.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(PageTreeNode.IsSelected))
                ShowOverlayScale(scale, row, node);
        };
        row.PreviewMouseLeftButtonDown += OnOverlayRowDown;
        if (slot.Tag is double)
            ShowOverlayScale(scale, row, node);

        var swatch = new Button
        {
            Width = 14,
            Height = 14,
            MinWidth = 0,
            MinHeight = 0,
            Margin = new Thickness(6, 0, 4, 0),
            Padding = new Thickness(0),
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1),
            Background = OverlaySwatchBrush(info.Color),
            VerticalAlignment = VerticalAlignment.Center,
            Tag = node
        };
        swatch.Click += OverlayColorClick;
        info.Swatch = swatch;
        right.Children.Add(swatch);

        var toggle = new ToggleButton
        {
            Content = "Visible",
            Margin = new Thickness(0),
            Padding = new Thickness(4, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsChecked = info.Visible,
            Tag = node
        };
        toggle.Click += OverlayVisibleClick;
        right.Children.Add(toggle);
    }

    private void PageTreePointerHover(object sender, MouseEventArgs e)
    {
        SetHotRow(RowAtHover(e.GetPosition(PageTree)));
    }

    private void SetHotRow(Border? row)
    {
        if (ReferenceEquals(_hotPageRow, row))
            return;

        var previous = _hotPageRow;
        _hotPageRow = row;
        if (previous is not null)
            PageTreeHover.SetIsHot(previous, false);

        if (row is not null)
            PageTreeHover.SetIsHot(row, true);

        if (previous is not null)
            ShowSlotButton(previous);

        if (row is not null)
            ShowSlotButton(row);
    }

    private Border? RowAtHover(Point point)
    {
        Border? found = null;
        var foundTop = double.NegativeInfinity;
        foreach (var row in _nodeSlotWatch)
        {
            if (!HoverContains(row, point, out var top))
                continue;

            if (found is not null && top < foundTop)
                continue;

            found = row;
            foundTop = top;
        }

        return found;
    }

    private bool HoverContains(Border row, Point point, out double top)
    {
        top = 0;
        if (!row.IsVisible || row.ActualHeight <= 0 || row.ActualWidth <= 0)
            return false;

        if (PresentationSource.FromVisual(row) is null)
            return false;

        var origin = row.TranslatePoint(new Point(0, 0), PageTree);
        top = origin.Y;
        var bottom = top + row.ActualHeight;
        if (point.Y < top || point.Y >= bottom)
            return false;

        var left = origin.X;
        var right = origin.X + row.ActualWidth;
        var slot = NamedChild<Canvas>(row, "NodeSlot");
        if (slot is not null
            && slot.Tag is double
            && slot.ActualWidth > 0
            && slot.ActualHeight > 0
            && PresentationSource.FromVisual(slot) is not null)
        {
            var slotOrigin = slot.TranslatePoint(new Point(0, 0), PageTree);
            left = Math.Min(left, slotOrigin.X);
            right = Math.Max(right, slotOrigin.X + slot.ActualWidth);
        }

        return point.X >= left && point.X < right;
    }

    private static void ShowOverlayScale(Button scale, Border row, PageTreeNode node)
    {
        if (scale.Parent is not Canvas slot || slot.Tag is not double)
            return;

        var show = node.IsSelected || PageTreeHover.GetIsHot(row);
        scale.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        slot.IsHitTestVisible = show;
    }

    private void OnOverlayRowDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border row || row.DataContext is not PageTreeNode node)
            return;

        if (!_overlayNodes.ContainsKey(node))
            return;

        if (e.OriginalSource is DependencyObject source
            && (source is ButtonBase || FindAncestor<ButtonBase>(source) is not null))
            return;

        ShowParentPage(node);
    }

    private void ShowParentPage(PageTreeNode child)
    {
        if (_pageTreeEdit is not null)
            return;

        SelectOnly(child);
        if (child.Parent is not PageTreeNode parent || parent.IsFolder || parent.Id.Length == 0)
            return;

        var fullPath = TiffPath(parent.FilePath);
        var place = FrameCache.Place(parent.Id, fullPath);
        if (place is null)
            return;

        var previousHighlight = _shownHighlightPage;
        _shownHighlightPage = parent.Id;
        OpenListed(parent);
        var tab = SelectedSheetTab();
        var shown = tab is not null
            && string.Equals(tab.PageId, parent.Id, StringComparison.Ordinal)
            && tab.Frame is not null;
        if (!shown)
            _shownHighlightPage = previousHighlight;

        SelectOnly(child);
        ChooseTreeItem(child);
    }

    private void OverlayScaleRowClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not PageTreeNode node)
            return;

        if (!_overlayNodes.TryGetValue(node, out var info) || node.Parent is not PageTreeNode host)
            return;

        ShowParentPage(node);
        if (!OverlayScalePick.TryShow(this, out var mode))
            return;

        e.Handled = true;
        StartOverlayScale(host, info.Id, mode);
    }

    private void StartOverlayScale(PageTreeNode host, string overlayId, string mode)
    {
        if (host.Id.Length == 0 || overlayId.Length == 0 || mode.Length == 0)
            return;

        var sheet = ShownHostSheet(host.Id);
        if (sheet is null)
            return;

        sheet.BeginOverlayScale(mode, overlayId);
    }

    private SheetView? ShownHostSheet(string pageId)
    {
        var live = LiveOverlaySheet();
        if (live is not null && string.Equals(live.OverlayHostPageId(), pageId, StringComparison.Ordinal))
            return live;

        var selected = SelectedSheetTab();
        if (selected is not null && string.Equals(selected.PageId, pageId, StringComparison.Ordinal))
            return selected.View;

        if (_pageBannerWindow is not null
            && string.Equals(_pageBannerWindow.View.OverlayHostPageId(), pageId, StringComparison.Ordinal))
            return _pageBannerWindow.View;

        foreach (var tab in _sheetTabsOpen)
        {
            if (string.Equals(tab.PageId, pageId, StringComparison.Ordinal))
                return tab.View;
        }

        return null;
    }

    private void OverlayColorClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not PageTreeNode node)
            return;

        if (!_overlayNodes.ContainsKey(node))
            return;

        ShowParentPage(node);
        var menu = new ContextMenu
        {
            PlacementTarget = button,
            Placement = PlacementMode.Bottom
        };
        foreach (var choice in OverlayColors)
        {
            var item = new MenuItem
            {
                Header = choice.Name,
                Tag = choice.Hex
            };
            item.Click += (_, _) => ApplyOverlayColor(node, choice.Hex);
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
        e.Handled = true;
    }

    private void ApplyOverlayColor(PageTreeNode node, string color)
    {
        if (!_overlayNodes.TryGetValue(node, out var info))
            return;

        try
        {
            new PageOverlay().SetColor(info.Id, color);
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "Overlay", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        info.Color = color.ToUpperInvariant();
        if (info.Swatch is not null)
            info.Swatch.Background = OverlaySwatchBrush(info.Color);

        ShowStoredOverlays(node.Parent?.Id ?? "");
    }

    private void OverlayVisibleClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton toggle || toggle.Tag is not PageTreeNode node)
            return;

        if (!_overlayNodes.TryGetValue(node, out var info))
            return;

        ShowParentPage(node);
        var visible = toggle.IsChecked == true;
        try
        {
            new PageOverlay().SetVisible(info.Id, visible);
        }
        catch (Exception error)
        {
            toggle.IsChecked = info.Visible;
            MessageBox.Show(this, error.Message, "Overlay", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        info.Visible = visible;
        ShowStoredOverlays(node.Parent?.Id ?? "");
    }

    private static Brush OverlaySwatchBrush(string hex)
    {
        try
        {
            if (ColorConverter.ConvertFromString(hex) is Color color)
            {
                var brush = new SolidColorBrush(color);
                brush.Freeze();
                return brush;
            }
        }
        catch (FormatException)
        {
        }

        return Brushes.Transparent;
    }

    private static T? NamedChild<T>(DependencyObject parent, string name) where T : FrameworkElement
    {
        if (parent is T element && element.Name == name)
            return element;

        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var found = NamedChild<T>(VisualTreeHelper.GetChild(parent, i), name);
            if (found is not null)
                return found;
        }

        return null;
    }

    private static T? FindAncestor<T>(DependencyObject start) where T : DependencyObject
    {
        var current = VisualTreeHelper.GetParent(start);
        while (current is not null)
        {
            if (current is T found)
                return found;

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private static readonly OverlayColor[] OverlayColors =
    {
        new("Red", "#C00000"),
        new("Green", "#0A7A0A"),
        new("Blue", "#0047AB"),
        new("Orange", "#D45500"),
        new("Magenta", "#A000A0"),
        new("Cyan", "#007A8A")
    };

    private sealed class OverlayNodeInfo
    {
        public string Id { get; init; } = "";

        public string SourcePageId { get; init; } = "";

        public string Color { get; set; } = "";

        public bool Visible { get; set; } = true;

        public Button? Swatch { get; set; }
    }

    private sealed class OverlayColor(string name, string hex)
    {
        public string Name { get; } = name;

        public string Hex { get; } = hex;
    }
}

public static class PageTreeHover
{
    public static readonly DependencyProperty IsHotProperty = DependencyProperty.RegisterAttached(
        "IsHot",
        typeof(bool),
        typeof(PageTreeHover),
        new FrameworkPropertyMetadata(false));

    public static bool GetIsHot(DependencyObject element)
    {
        return (bool)element.GetValue(IsHotProperty);
    }

    public static void SetIsHot(DependencyObject element, bool value)
    {
        element.SetValue(IsHotProperty, value);
    }
}
