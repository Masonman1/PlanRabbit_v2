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

    private readonly Dictionary<PageTreeNode, OverlayNodeInfo> _overlayNodes = new();

    private bool _overlayTreeHooked;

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
            node.PropertyChanged -= OnOverlayNodeSelected;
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
                        Kind = PageTreeKind.Overlay,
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
                    child.PropertyChanged += OnOverlayNodeSelected;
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

        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            ToggleMarked(node);
            e.Handled = true;
            return;
        }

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
        var place = SheetPlace(parent.Id, fullPath);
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

    private void OnOverlayNodeSelected(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PageTreeNode.IsSelected))
            RefreshCommands();
    }

    private bool OverlayChildSelected()
    {
        foreach (var pair in _overlayNodes)
        {
            if (pair.Key.IsSelected)
                return true;
        }

        return false;
    }

    private bool DeleteOverlayRows(List<string> ids, List<string> hosts)
    {
        string? failed = null;
        foreach (var id in ids)
        {
            try
            {
                new PageOverlay().Delete(id);
            }
            catch (Exception error)
            {
                failed = error.Message;
                break;
            }
        }

        FillOverlayChildren();
        foreach (var host in hosts)
            ShowStoredOverlays(host);

        if (failed is null)
            return true;

        MessageBox.Show(this, failed, "Delete", MessageBoxButton.OK, MessageBoxImage.Warning);
        return false;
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
