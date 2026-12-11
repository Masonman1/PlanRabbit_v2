using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private readonly Dictionary<PageTreeNode, OverlayNodeInfo> _overlayNodes = new();

    private bool _overlayTreeHooked;

    private void OverlayTreeLoaded(object sender, RoutedEventArgs e)
    {
        if (_overlayTreeHooked)
            return;

        _overlayTreeHooked = true;
        PageTree.FolderFactory = PageFolderNode;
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
        var item = PageTree.ContainerOf(host);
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

        if (Session.Phase != JobSession.State.Open || !JobStore.IsComplete(_openFolder))
            return;

        var rows = new PageOverlay().ListedFor(_openFolder);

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
        ShowPageVisibleButtons();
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
            if (node.Kind != PageTreeKind.Folder
                && node.Id.Length > 0
                && pending.TryGetValue(node.Id, out var rows))
            {
                foreach (var row in rows)
                {
                    var child = new PageTreeNode
                    {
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
            if (node.Kind != PageTreeKind.Folder && node.Id.Length > 0 && !_overlayNodes.ContainsKey(node))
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

        if (page.Kind == PageTreeKind.Folder || page.Id.Length == 0 || _overlayNodes.ContainsKey(page))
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

    private void PageRowReady(object sender, SlotRowArgs e)
    {
        if (e.Row.DataContext is not PageTreeNode)
            return;

        FillTreeRow(e.Row);
        PlacePageVisible(e.Row);
    }

    private void OnOverlayRowDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        if (sender is not Border row || row.DataContext is not PageTreeNode node)
            return;

        if (node.Kind != PageTreeKind.Overlay || PageTree.Editing is not null)
            return;

        if (e.OriginalSource is DependencyObject source
            && (source is ButtonBase || SlotTreeView.Ancestor<ButtonBase>(source) is not null))
            return;

        QueueTreeClick(node);
        e.Handled = true;
    }

    private void ShowParentPage(PageTreeNode child)
    {
        if (PageTree.Editing is not null)
            return;

        SelectOnly(child);
        if (child.Parent is not PageTreeNode parent || parent.Kind == PageTreeKind.Folder || parent.Id.Length == 0)
            return;

        var folder = _openFolder;
        var fullPath = JobStore.JobFileFor(folder, parent.FilePath);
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

        if (!_overlayNodes.TryGetValue(node, out var info))
            return;

        ShowParentPage(node);
        var owner = Window.GetWindow(button) ?? this;
        if (ColorDialog.TryPick(owner, info.Color, out var hex))
            ApplyOverlayColor(node, hex);

        e.Handled = true;
    }

    private void ApplyOverlayColor(PageTreeNode node, string color)
    {
        if (!_overlayNodes.TryGetValue(node, out var info))
            return;

        string? missing;
        while (true)
        {
            try
            {
                missing = new PageOverlay().SetColorFor(_openFolder, info.Id, color);
                break;
            }
            catch (Exception error) when ((error is IOException
                or UnauthorizedAccessException
                or System.Data.Common.DbException) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error) when (error is IOException
                or UnauthorizedAccessException
                or System.Data.Common.DbException)
            {
                MessageBox.Show(this, error.Message, "Overlay", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        if (missing is not null)
        {
            MessageBox.Show(this, missing, "Overlay", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        info.Color = color.ToUpperInvariant();
        if (info.Swatch is not null)
            info.Swatch.Background = ListRowFormat.Swatch(info.Color);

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
        string? missing;
        while (true)
        {
            try
            {
                missing = new PageOverlay().SetVisibleFor(_openFolder, info.Id, visible);
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                toggle.IsChecked = info.Visible;
                return;
            }
            catch (Exception error)
            {
                toggle.IsChecked = info.Visible;
                MessageBox.Show(this, error.Message, "Overlay", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        if (missing is not null)
        {
            toggle.IsChecked = info.Visible;
            MessageBox.Show(this, missing, "Overlay", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        info.Visible = visible;
        ShowStoredOverlays(node.Parent?.Id ?? "");
        ShowPageVisibleButtons();
    }

    private string? SavePageOverlays(string pageId, bool visible)
    {
        if (pageId.Length == 0)
            return null;

        var folder = _openFolder;
        foreach (var row in new PageOverlay().ListedFor(folder))
        {
            if (!string.Equals(row.HostPageId, pageId, StringComparison.Ordinal) || row.Id.Length == 0)
                continue;

            var missing = new PageOverlay().SetVisibleFor(folder, row.Id, visible);
            if (missing is not null)
                return missing;
        }

        return null;
    }

    private void ApplyPageOverlays(string pageId)
    {
        if (Session.Phase != JobSession.State.Open || !JobStore.IsComplete(_openFolder))
            return;

        var visible = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var row in new PageOverlay().ListedFor(_openFolder))
        {
            if (row.Id.Length == 0)
                continue;

            visible[row.Id] = row.Visible;
        }

        foreach (var pair in _overlayNodes)
        {
            if (pair.Key.Parent is not PageTreeNode host
                || !string.Equals(host.Id, pageId, StringComparison.Ordinal))
                continue;

            if (!visible.TryGetValue(pair.Value.Id, out var shown))
                continue;

            pair.Value.Visible = shown;
            if (pair.Value.VisibleToggle is not null && pair.Value.VisibleToggle.IsChecked != shown)
                pair.Value.VisibleToggle.IsChecked = shown;
        }

        ShowStoredOverlays(pageId);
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
        var folder = _openFolder;
        foreach (var id in ids)
        {
            var stop = false;
            while (true)
            {
                try
                {
                    var missing = new PageOverlay().DeleteFor(folder, id);
                    if (missing is not null)
                        failed = missing;

                    break;
                }
                catch (Exception error) when (ExternalFault.Is(error))
                {
                    if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                        continue;

                    stop = true;
                    break;
                }
                catch (Exception error)
                {
                    failed = error.Message;
                    break;
                }
            }

            if (stop)
            {
                FillOverlayChildren();
                foreach (var host in hosts)
                    ShowStoredOverlays(host);

                return false;
            }

            if (failed is not null)
                break;
        }

        FillOverlayChildren();
        foreach (var host in hosts)
            ShowStoredOverlays(host);

        if (failed is null)
            return true;

        MessageBox.Show(this, failed, "Delete", MessageBoxButton.OK, MessageBoxImage.Warning);
        return false;
    }

    private sealed class OverlayNodeInfo
    {
        public string Id { get; init; } = "";

        public string SourcePageId { get; init; } = "";

        public string Color { get; set; } = "";

        public bool Visible { get; set; } = true;

        public Button? Swatch { get; set; }

        public ToggleButton? VisibleToggle { get; set; }
    }
}
