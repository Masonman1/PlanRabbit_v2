using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private static readonly SolidColorBrush InstanceStartBrush = FrozenBrush(0x0A, 0x7A, 0x0A);

    private static readonly SolidColorBrush InstanceStopBrush = FrozenBrush(0xC0, 0x00, 0x00);

    private readonly Dictionary<PageTreeNode, InstanceNodeInfo> _instanceNodes = new();

    private readonly Dictionary<string, string> _instanceToolNames = new(StringComparer.Ordinal);

    private List<GeometryInstance> _instanceRows = new();

    private SheetView? _instanceLiveSheet;

    private string _instanceLivePage = "";

    private string _instanceLiveArmed = "";

    private string _instanceLiveTool = "";

    private string _instanceLiveWindowTool = "";

    private int _instanceLivePoints = -1;

    private double _instanceLiveBandX;

    private double _instanceLiveBandY;

    private bool _instanceLiveBand;

    private bool _instanceSeen;

    private bool _instanceReload = true;

    private bool _instanceApplying;

    private bool _instanceTreeHooked;

    private void EnsureInstanceTree()
    {
        if (_instanceTreeHooked)
            return;

        _instanceTreeHooked = true;
        var descriptor = DependencyPropertyDescriptor.FromProperty(ItemsControl.ItemsSourceProperty, typeof(TreeView));
        descriptor.AddValueChanged(PageTree, OnInstanceTreeSource);
        AddHandler(MouseMoveEvent, new MouseEventHandler(OnInstanceMove), true);
        AddHandler(MouseLeftButtonDownEvent, new MouseButtonEventHandler(OnInstanceClick), true);
        AddHandler(MouseLeftButtonUpEvent, new MouseButtonEventHandler(OnInstanceClick), true);
        AddHandler(KeyUpEvent, new KeyEventHandler(OnInstanceKey), true);
        Activated += OnInstanceActivated;
        Dispatcher.BeginInvoke(new Action(ShowInstanceChildren), DispatcherPriority.Loaded);
    }

    private void OnInstanceTreeSource(object? sender, EventArgs e)
    {
        _instanceReload = true;
        Dispatcher.BeginInvoke(new Action(ShowInstanceChildren), DispatcherPriority.Loaded);
    }

    private void OnInstanceActivated(object? sender, EventArgs e)
    {
        _instanceReload = true;
        ShowInstanceChildren();
    }

    private void OnInstanceMove(object sender, MouseEventArgs e)
    {
        ShowInstanceChildren();
    }

    private void OnInstanceClick(object sender, MouseButtonEventArgs e)
    {
        ShowInstanceChildren();
    }

    private void OnInstanceKey(object sender, KeyEventArgs e)
    {
        ShowInstanceChildren();
    }

    private void ShowInstanceChildren()
    {
        if (_instanceApplying)
            return;

        var sheet = Sheet;
        var page = ActiveInstancePage();
        var armed = NextFinish?.Id ?? "";
        var tool = sheet.ArmedToolId ?? "";
        var windowTool = ArmedToolId ?? "";
        var points = sheet.Draft.Points.Count;
        var band = false;
        var bandX = 0.0;
        var bandY = 0.0;
        if (sheet.Draft.RubberBandEnd is GeometryPoint rubber)
        {
            band = true;
            bandX = rubber.X;
            bandY = rubber.Y;
        }

        var structure = _instanceReload
            || !_instanceSeen
            || !string.Equals(page, _instanceLivePage, StringComparison.Ordinal)
            || !string.Equals(armed, _instanceLiveArmed, StringComparison.Ordinal)
            || (_instanceSeen && points < _instanceLivePoints);
        var face = structure
            || !ReferenceEquals(sheet, _instanceLiveSheet)
            || !string.Equals(tool, _instanceLiveTool, StringComparison.Ordinal)
            || !string.Equals(windowTool, _instanceLiveWindowTool, StringComparison.Ordinal)
            || points != _instanceLivePoints
            || band != _instanceLiveBand
            || bandX != _instanceLiveBandX
            || bandY != _instanceLiveBandY;
        if (_instanceSeen && !face)
            return;

        _instanceApplying = true;
        try
        {
            _instanceReload = false;
            _instanceSeen = true;
            _instanceLiveSheet = sheet;
            _instanceLivePage = page;
            _instanceLiveArmed = armed;
            _instanceLiveTool = tool;
            _instanceLiveWindowTool = windowTool;
            _instanceLivePoints = points;
            _instanceLiveBand = band;
            _instanceLiveBandX = bandX;
            _instanceLiveBandY = bandY;

            if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            {
                DetachInstanceNodes();
                _instanceRows = new List<GeometryInstance>();
                return;
            }

            if (structure)
            {
                _instanceRows = InstanceRows();
                LoadInstanceToolNames();
                SyncInstanceChildren(roots);
            }

            PaintInstanceFaces();
        }
        finally
        {
            _instanceApplying = false;
        }
    }

    private void FillInstanceSlot(Border row)
    {
        if (row.DataContext is not PageTreeNode node || !_instanceNodes.TryGetValue(node, out var info))
            return;

        var slot = NamedChild<Canvas>(row, "NodeSlot");
        var right = NamedChild<StackPanel>(row, "NodeRight");
        if (slot is null || right is null)
            return;

        if (info.Circle is null)
        {
            if (slot.Children.Count > 0)
                return;

            var circle = new Ellipse
            {
                Tag = node,
                Fill = InstanceStartBrush,
                IsHitTestVisible = true
            };
            circle.AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnInstanceCircleClick), true);
            slot.Children.Add(circle);
            info.Circle = circle;
            row.PreviewMouseLeftButtonDown += OnInstanceRowDown;
            FitSlotButton(slot, row);
        }

        slot.IsHitTestVisible = true;

        if (info.Total is null)
        {
            if (right.Children.Count > 0)
                return;

            info.Total = new TextBlock
            {
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            right.Children.Add(info.Total);
        }

        if (info.Instance is not null)
            ApplyInstanceFace(node, info);
    }

    private void OnInstanceRowDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        if (sender is not Border row || row.DataContext is not PageTreeNode node)
            return;

        if (!_instanceNodes.ContainsKey(node) || _pageTreeEdit is not null)
            return;

        if (e.OriginalSource is DependencyObject source
            && (source is Ellipse || FindAncestor<Ellipse>(source) is not null))
            return;

        SelectInstanceChild(node);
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
        if (ArmedToolId != LinearToolId && Sheet.ArmedToolId != LinearToolId)
            ArmInstanceTool(instance);

        if (DraftOpenFor(instance))
            Sheet.FinishFreehandDraft();

        ListArmInstance(instance);
    }

    private bool DraftOpenFor(GeometryInstance instance)
    {
        if (instance.Id.Length == 0)
            return false;

        if (NextFinish is not GeometryInstance armed
            || !string.Equals(armed.Id, instance.Id, StringComparison.Ordinal))
            return false;

        return Sheet.Draft.Points.Count >= 2;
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

    private void SyncInstanceChildren(IEnumerable<PageTreeNode> roots)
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
                Instance = item.Instance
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

        return NextFinish is GeometryInstance armed
            && string.Equals(armed.Id, instance.Id, StringComparison.Ordinal);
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

        public Ellipse? Circle { get; set; }

        public TextBlock? Total { get; set; }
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
