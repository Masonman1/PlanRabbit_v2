using System.Collections.Specialized;
using System.ComponentModel;
using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private static readonly SolidColorBrush InstanceStartBrush = FrozenBrush(0x0A, 0x7A, 0x0A);

    private static readonly SolidColorBrush InstanceStopBrush = FrozenBrush(0xC0, 0x00, 0x00);

    private readonly Dictionary<PageTreeNode, InstanceNodeInfo> _instanceNodes = new();

    private readonly Dictionary<string, string> _instanceToolNames = new(StringComparer.Ordinal);

    private List<GeometryInstance> _instanceRows = new();

    private bool _instanceApplying;

    private bool _instanceTreeHooked;

    private bool _instanceStructureQueued;

    private bool _instanceStructureReady;

    private string _instanceStructurePage = "";

    private string _instanceStructureArmed = "";

    private void EnsureInstanceTree()
    {
        if (_instanceTreeHooked)
            return;

        _instanceTreeHooked = true;
        var descriptor = DependencyPropertyDescriptor.FromProperty(ItemsControl.ItemsSourceProperty, typeof(TreeView));
        descriptor.AddValueChanged(PageTree, OnInstanceTreeSource);
        ((INotifyCollectionChanged)PageItems.Items).CollectionChanged += OnInstanceRowsChanged;
        Activated += OnInstanceActivated;
        Closed += (_, _) => CompositionTarget.Rendering -= OnInstanceFaceFrame;
        CompositionTarget.Rendering += OnInstanceFaceFrame;
        QueueInstanceStructure();
    }

    private void OnInstanceTreeSource(object? sender, EventArgs e)
    {
        QueueInstanceStructure();
    }

    private void OnInstanceActivated(object? sender, EventArgs e)
    {
        SyncInstanceStructure();
    }

    private void OnInstanceRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        QueueInstanceStructure();
    }

    private void OnInstanceFaceFrame(object? sender, EventArgs e)
    {
        if (_instanceApplying)
            return;

        if (InstanceChildrenChanged())
            SyncInstanceStructure();
        else
            PaintInstanceFaces();
    }

    private bool InstanceChildrenChanged()
    {
        if (!_instanceStructureReady)
            return true;

        return !string.Equals(ActiveInstancePage(), _instanceStructurePage, StringComparison.Ordinal)
            || !string.Equals(NextFinish?.Id ?? "", _instanceStructureArmed, StringComparison.Ordinal);
    }

    private void QueueInstanceStructure()
    {
        if (_instanceStructureQueued)
            return;

        _instanceStructureQueued = true;
        Dispatcher.BeginInvoke(
            new Action(() =>
            {
                _instanceStructureQueued = false;
                SyncInstanceStructure();
            }),
            DispatcherPriority.Loaded);
    }

    private void SyncInstanceStructure()
    {
        if (_instanceApplying)
            return;

        _instanceApplying = true;
        try
        {
            _instanceStructureReady = true;
            _instanceStructurePage = ActiveInstancePage();
            _instanceStructureArmed = NextFinish?.Id ?? "";

            if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            {
                DetachInstanceNodes();
                _instanceRows = new List<GeometryInstance>();
                return;
            }

            _instanceRows = InstanceRows();
            var shown = ReadInstancePages();
            LoadInstanceToolNames();
            SyncInstanceChildren(roots, shown);
            PaintInstanceFaces();
            ShowPageVisibleButtons();
        }
        finally
        {
            _instanceApplying = false;
        }
    }

    private void OnInstanceRowDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        if (sender is not Border row || row.DataContext is not PageTreeNode node)
            return;

        if (node.Kind != PageTreeKind.Instance || _pageTreeEdit is not null)
            return;

        if (e.OriginalSource is DependencyObject source
            && (source is Ellipse
                || FindAncestor<Ellipse>(source) is not null
                || source is ButtonBase
                || FindAncestor<ButtonBase>(source) is not null))
            return;

        QueueTreeClick(node);
        e.Handled = true;
    }

    private void OnInstanceCircleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        if (sender is not Ellipse circle || circle.Tag is not PageTreeNode node)
            return;

        if (!_instanceNodes.TryGetValue(node, out var info) || info.Instance is not GeometryInstance instance)
            return;

        if (instance.Id.Length == 0)
            return;

        e.Handled = true;
        if (ArmedOnPage(instance, info.PageId, ActiveInstancePage()))
        {
            Sheet.Stop();
            SyncInstanceStructure();
            return;
        }

        if (PageHasScale())
            Sheet.Arm(instance);

        SyncInstanceStructure();
    }

    private List<GeometryInstance> InstanceRows()
    {
        var rows = new List<GeometryInstance>();
        foreach (var instance in LoadListedInstances())
        {
            if (instance.Id.Length == 0)
                continue;

            rows.Add(instance);
        }

        if (NextFinish is not GeometryInstance armed || armed.Id.Length == 0)
            return rows;

        foreach (var instance in rows)
        {
            if (string.Equals(instance.Id, armed.Id, StringComparison.Ordinal))
                return rows;
        }

        rows.Add(armed);
        return rows;
    }

    private void LoadInstanceToolNames()
    {
        _instanceToolNames.Clear();
        foreach (var tool in LinearToolList.Load())
        {
            if (tool.Id.Length == 0)
                continue;

            _instanceToolNames[tool.Id] = tool.Name.Length == 0 ? ToolTemplate.LinearName : tool.Name;
        }
    }

    private void SyncInstanceChildren(IEnumerable<PageTreeNode> roots, Dictionary<string, bool>? shown)
    {
        var wanted = WantedInstances(roots);
        foreach (var node in _instanceNodes.Keys.ToList())
        {
            if (!_instanceNodes.TryGetValue(node, out var info))
                continue;

            var keep = false;
            foreach (var item in wanted)
            {
                if (!string.Equals(item.Instance.Id, info.InstanceId, StringComparison.Ordinal))
                    continue;

                if (!string.Equals(item.Page.Id, info.PageId, StringComparison.Ordinal))
                    continue;

                if (!ReferenceEquals(node.Parent, item.Page))
                    continue;

                info.Instance = item.Instance;
                if (shown is not null)
                    info.Visible = PageShown(shown, item.Instance.Id, item.Page.Id);
                keep = true;
                break;
            }

            if (keep)
                continue;

            node.Parent?.Children.Remove(node);
            node.Parent = null;
            _instanceNodes.Remove(node);
        }

        foreach (var item in wanted)
        {
            if (InstanceNodeExists(item))
                continue;

            var child = new PageTreeNode
            {
                IsFolder = false,
                Kind = PageTreeKind.Instance,
                Name = InstanceToolName(item.Instance),
                Parent = item.Page,
                ParentId = item.Page.Id
            };
            _instanceNodes[child] = new InstanceNodeInfo
            {
                InstanceId = item.Instance.Id,
                PageId = item.Page.Id,
                Instance = item.Instance,
                Visible = shown is null || PageShown(shown, item.Instance.Id, item.Page.Id)
            };
            item.Page.Children.Add(child);
            RevealInstancePage(item.Page);
        }
    }

    private bool InstanceNodeExists(InstancePlace item)
    {
        foreach (var pair in _instanceNodes)
        {
            if (!string.Equals(pair.Value.InstanceId, item.Instance.Id, StringComparison.Ordinal))
                continue;

            if (!string.Equals(pair.Value.PageId, item.Page.Id, StringComparison.Ordinal))
                continue;

            if (ReferenceEquals(pair.Key.Parent, item.Page))
                return true;
        }

        return false;
    }

    private List<InstancePlace> WantedInstances(IEnumerable<PageTreeNode> roots)
    {
        var pages = new List<PageTreeNode>();
        CollectInstancePages(roots, pages);
        var active = ActiveInstancePage();
        var wanted = new List<InstancePlace>();
        foreach (var page in pages)
        {
            foreach (var instance in _instanceRows)
            {
                if (OnInstancePage(instance, page.Id) || ArmedOnPage(instance, page.Id, active))
                    wanted.Add(new InstancePlace(page, instance));
            }
        }

        return wanted;
    }

    private static void CollectInstancePages(IEnumerable<PageTreeNode> nodes, List<PageTreeNode> pages)
    {
        foreach (var node in nodes)
        {
            if (!node.IsFolder && node.Id.Length > 0)
                pages.Add(node);

            if (node.Children.Count > 0)
                CollectInstancePages(node.Children, pages);
        }
    }

    private void PaintInstanceFaces()
    {
        foreach (var pair in _instanceNodes)
        {
            if (pair.Value.Instance is null)
                continue;

            ApplyInstanceFace(pair.Key, pair.Value);
        }
    }

    private void ApplyInstanceFace(PageTreeNode node, InstanceNodeInfo info)
    {
        if (info.Instance is not GeometryInstance instance)
            return;

        var name = InstanceToolName(instance);
        if (!string.Equals(node.Name, name, StringComparison.Ordinal))
            node.Name = name;

        var sections = new List<GeometrySection>();
        foreach (var section in instance.Sections)
        {
            if (string.Equals(section.PageId, info.PageId, StringComparison.Ordinal))
                sections.Add(section);
        }

        var text = ListRowFormat.FormatLength(PageListLength(instance, sections));
        if (info.Total is not null && !string.Equals(info.Total.Text, text, StringComparison.Ordinal))
            info.Total.Text = text;

        PaintInstanceCluster(node, info, instance);

        if (info.Circle is null)
            return;

        info.Circle.IsHitTestVisible = true;
        if (info.Circle.Parent is Canvas circleSlot)
            circleSlot.IsHitTestVisible = true;

        var brush = ArmedOnPage(instance, info.PageId, ActiveInstancePage())
            ? InstanceStopBrush
            : InstanceStartBrush;
        if (!ReferenceEquals(info.Circle.Fill, brush))
            info.Circle.Fill = brush;
    }

    private void RevealInstancePage(PageTreeNode page)
    {
        Reveal(page);
        var item = ContainerOf(PageTree, page);
        if (item is null || item.IsExpanded)
            return;

        item.IsExpanded = true;
    }

    private void DetachInstanceNodes()
    {
        foreach (var node in _instanceNodes.Keys.ToList())
        {
            node.Parent?.Children.Remove(node);
            node.Parent = null;
        }

        _instanceNodes.Clear();
    }

    private string ActiveInstancePage()
    {
        var shown = LastPage.ShownPage();
        if (!string.IsNullOrEmpty(shown))
            return shown;

        return Sheet.ScalePageId();
    }

    private bool ArmedOnPage(GeometryInstance instance, string pageId, string active)
    {
        if (active.Length == 0 || instance.Id.Length == 0)
            return false;

        if (!string.Equals(pageId, active, StringComparison.Ordinal))
            return false;

        return Sheet.StopCircle(instance.Id);
    }

    private static bool OnInstancePage(GeometryInstance instance, string pageId)
    {
        if (pageId.Length == 0)
            return false;

        foreach (var section in instance.Sections)
        {
            if (string.Equals(section.PageId, pageId, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private string InstanceToolName(GeometryInstance instance)
    {
        if (string.Equals(instance.ToolId, LinearToolId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(instance.ToolId, ToolTemplate.LinearDefaultId, StringComparison.OrdinalIgnoreCase))
            return ToolTemplate.LinearName;

        if (instance.ToolId.Length > 0
            && _instanceToolNames.TryGetValue(instance.ToolId, out var name)
            && name.Length > 0)
            return name;

        return ToolTemplate.LinearName;
    }

    private void PaintInstanceCluster(PageTreeNode node, InstanceNodeInfo info, GeometryInstance instance)
    {
        EnsureInstanceCluster(node, info);
        var color = instance.Color ?? "";
        if (info.Swatch is not null && !string.Equals(info.ShownColor, color, StringComparison.Ordinal))
        {
            info.Swatch.Background = OverlaySwatchBrush(color);
            info.ShownColor = color;
        }

        if (info.VisibleToggle is not null && info.VisibleToggle.IsChecked != info.Visible)
            info.VisibleToggle.IsChecked = info.Visible;
    }

    private void EnsureInstanceCluster(PageTreeNode node, InstanceNodeInfo info)
    {
        if (info.Swatch is not null || info.Total?.Parent is not StackPanel right)
            return;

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
            VerticalAlignment = VerticalAlignment.Center,
            Tag = node
        };
        swatch.Click += InstanceColorClick;

        var toggle = new ToggleButton
        {
            Content = "Visible",
            Margin = new Thickness(0),
            Padding = new Thickness(4, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Tag = node
        };
        toggle.Click += InstanceVisibleClick;

        var index = right.Children.IndexOf(info.Total);
        if (index < 0)
            index = right.Children.Count;

        right.Children.Insert(index, swatch);
        right.Children.Insert(index + 1, toggle);
        info.Swatch = swatch;
        info.VisibleToggle = toggle;
    }

    private void InstanceColorClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not PageTreeNode node)
            return;

        if (!_instanceNodes.TryGetValue(node, out var info) || info.Instance is not GeometryInstance instance)
            return;

        ShowInstanceColors(button, instance);
        e.Handled = true;
    }

    private void ShowInstanceColors(FrameworkElement target, GeometryInstance instance)
    {
        if (instance.Id.Length == 0)
            return;

        var menu = new ContextMenu
        {
            PlacementTarget = target,
            Placement = PlacementMode.Bottom
        };
        foreach (var choice in OverlayColors)
        {
            var item = new MenuItem
            {
                Header = choice.Name,
                Tag = choice.Hex
            };
            item.Click += (_, _) => ApplyInstanceColor(instance, choice.Hex);
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    private void ApplyInstanceColor(GeometryInstance instance, string color)
    {
        if (instance.Id.Length == 0)
            return;

        var stored = color.ToUpperInvariant();
        var previous = instance.Color;
        instance.Color = stored;
        try
        {
            SaveInstanceFace(instance);
        }
        catch (Exception error)
        {
            instance.Color = previous;
            MessageBox.Show(this, error.Message, "Instance", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ShareInstanceFace(instance);
        PaintInstanceFaces();
        RepaintInstanceSections();
        PaintSummaryColor(instance);
    }

    private void InstanceVisibleClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton toggle || toggle.Tag is not PageTreeNode node)
            return;

        if (!_instanceNodes.TryGetValue(node, out var info) || info.Instance is not GeometryInstance instance)
            return;

        if (instance.Id.Length == 0)
            return;

        var visible = toggle.IsChecked == true;
        var previous = info.Visible;
        info.Visible = visible;
        try
        {
            SaveInstancePage(instance.Id, info.PageId, visible);
        }
        catch (Exception error)
        {
            info.Visible = previous;
            toggle.IsChecked = previous;
            MessageBox.Show(this, error.Message, "Instance", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ApplyStoredVisibility(instance.Id);
        e.Handled = true;
    }

    private Dictionary<string, bool>? ReadInstancePages()
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return null;

        try
        {
            var path = System.IO.Path.Combine(JobStore.OpenFolder, "project.sqlite");
            var shown = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var row in new GeometryStore(path).ReadPageVisible())
            {
                if (row.InstanceId.Length == 0 || row.PageId.Length == 0)
                    continue;

                shown[row.InstanceId + "\n" + row.PageId] = row.Visible;
            }

            return shown;
        }
        catch (Exception error) when (error is IOException
            or ArgumentException
            or InvalidOperationException
            or DbException)
        {
            return null;
        }
    }

    private static bool PageShown(Dictionary<string, bool> shown, string instanceId, string pageId)
    {
        if (shown.TryGetValue(instanceId + "\n" + pageId, out var visible))
            return visible;

        return true;
    }

    private static void SaveInstanceFace(GeometryInstance instance)
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            throw new InvalidOperationException("Job is not open.");

        var path = System.IO.Path.Combine(JobStore.OpenFolder, "project.sqlite");
        new GeometryStore(path).WriteInstance(instance);
    }

    private static void SaveInstancePage(string instanceId, string pageId, bool visible)
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            throw new InvalidOperationException("Job is not open.");

        var path = System.IO.Path.Combine(JobStore.OpenFolder, "project.sqlite");
        new GeometryStore(path).WritePageVisible(instanceId, pageId, visible);
    }

    private static void SaveInstanceVisible(string instanceId, bool visible)
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            throw new InvalidOperationException("Job is not open.");

        var path = System.IO.Path.Combine(JobStore.OpenFolder, "project.sqlite");
        new GeometryStore(path).WriteInstanceVisible(instanceId, visible);
    }

    private void ApplyStoredVisibility(string instanceId)
    {
        var shown = ReadInstancePages();
        if (shown is not null)
        {
            foreach (var pair in _instanceNodes)
            {
                if (!string.Equals(pair.Value.InstanceId, instanceId, StringComparison.Ordinal))
                    continue;

                if (pair.Value.Instance is not GeometryInstance instance || !OnInstancePage(instance, pair.Value.PageId))
                    continue;

                pair.Value.Visible = PageShown(shown, instanceId, pair.Value.PageId);
            }

            RefreshSummaryVisible(instanceId, shown);
        }

        PaintInstanceFaces();
        RepaintInstanceSections();
        ShowPageVisibleButtons();
    }

    private static void SavePageInstances(string pageId, bool visible)
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            throw new InvalidOperationException("Job is not open.");

        var path = System.IO.Path.Combine(JobStore.OpenFolder, "project.sqlite");
        new GeometryStore(path).WritePageSectionsVisible(pageId, visible);
    }

    private void ApplyPageInstances(string pageId)
    {
        var shown = ReadInstancePages();
        if (shown is not null)
        {
            var touched = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pair in _instanceNodes)
            {
                if (!string.Equals(pair.Value.PageId, pageId, StringComparison.Ordinal))
                    continue;

                if (pair.Value.Instance is not GeometryInstance instance || !OnInstancePage(instance, pageId))
                    continue;

                pair.Value.Visible = PageShown(shown, instance.Id, pageId);
                touched.Add(instance.Id);
            }

            foreach (var instance in _instanceRows)
            {
                if (instance.Id.Length == 0 || !OnInstancePage(instance, pageId))
                    continue;

                touched.Add(instance.Id);
            }

            foreach (var id in touched)
                RefreshSummaryVisible(id, shown);
        }

        PaintInstanceFaces();
        RepaintInstanceSections();
    }

    private void RefreshSummaryVisible(string instanceId, Dictionary<string, bool> shown)
    {
        foreach (var entry in PageItems.Items)
        {
            if (entry is not ListBoxItem item || item.Tag is not GeometryInstance instance)
                continue;

            if (!string.Equals(instance.Id, instanceId, StringComparison.Ordinal))
                continue;

            var visible = InstanceShown(instance, shown);
            if (item.Content is not Panel panel)
                continue;

            foreach (var child in panel.Children)
            {
                if (child is not ToggleButton toggle || toggle.IsChecked == visible)
                    continue;

                toggle.IsChecked = visible;
            }
        }
    }

    private void PaintSummaryColor(GeometryInstance source)
    {
        var color = source.Color ?? "";
        foreach (var entry in PageItems.Items)
        {
            if (entry is not ListBoxItem item || item.Tag is not GeometryInstance instance)
                continue;

            if (!string.Equals(instance.Id, source.Id, StringComparison.Ordinal))
                continue;

            instance.Color = color;
            if (item.Content is not Panel panel)
                continue;

            foreach (var child in panel.Children)
            {
                if (child is not Button button)
                    continue;

                button.Background = ListRowFormat.Swatch(color);
            }
        }
    }

    private void RepaintInstanceSections()
    {
        var painted = new HashSet<SheetView>();
        PaintInstanceSheet(Sheet, painted);
        PaintInstanceSheet(PageBannerSheet(), painted);
        if (_pageBannerWindow is not null)
            PaintInstanceSheet(_pageBannerWindow.View, painted);

        foreach (var tab in _sheetTabsOpen)
            PaintInstanceSheet(tab.View, painted);
    }

    private static void PaintInstanceSheet(SheetView? view, HashSet<SheetView> painted)
    {
        if (view is null || !painted.Add(view))
            return;

        view.RepaintSections();
    }

    private void ShareInstanceFace(GeometryInstance source)
    {
        foreach (var row in _instanceRows)
        {
            if (ReferenceEquals(row, source))
                continue;

            if (!string.Equals(row.Id, source.Id, StringComparison.Ordinal))
                continue;

            row.Color = source.Color;
        }

        foreach (var pair in _instanceNodes)
        {
            var other = pair.Value.Instance;
            if (other is null || ReferenceEquals(other, source))
                continue;

            if (!string.Equals(other.Id, source.Id, StringComparison.Ordinal))
                continue;

            other.Color = source.Color;
        }

        if (NextFinish is not GeometryInstance armed
            || ReferenceEquals(armed, source)
            || !string.Equals(armed.Id, source.Id, StringComparison.Ordinal))
            return;

        armed.Color = source.Color;
    }

    private static SolidColorBrush FrozenBrush(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }

    private sealed class InstanceNodeInfo
    {
        public string InstanceId { get; init; } = "";

        public string PageId { get; init; } = "";

        public GeometryInstance? Instance { get; set; }

        public bool Visible { get; set; } = true;

        public Ellipse? Circle { get; set; }

        public TextBlock? Total { get; set; }

        public Button? Swatch { get; set; }

        public ToggleButton? VisibleToggle { get; set; }

        public string? ShownColor { get; set; }
    }

    private readonly struct InstancePlace
    {
        public InstancePlace(PageTreeNode page, GeometryInstance instance)
        {
            Page = page;
            Instance = instance;
        }

        public PageTreeNode Page { get; }

        public GeometryInstance Instance { get; }
    }
}
