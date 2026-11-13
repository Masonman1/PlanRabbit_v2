using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Workbench.Editor;

public partial class SlotTreeView
{
    private Point? _pressPoint;

    private SlotNode? _pressNode;

    private bool _pressControl;

    private bool _pressShift;

    private bool _pressSelected;

    private bool _dragged;

    private bool _dragInside;

    private Point _dragPoint;

    private SlotDrag? _drag;

    private SlotDragAdorner? _mark;

    private int _scrollTick;

    private DispatcherTimer? _scrollTimer;

    public event EventHandler<SlotMoveArgs>? Moving;

    public event EventHandler<SlotMoveArgs>? Moved;

    public event EventHandler<SlotNodeArgs>? NodeSelected;

    public SlotNode? PressedNode => _pressNode;

    public void ArmClick(SlotNode node)
    {
        _pressPoint = null;
        _pressNode = node;
        _pressControl = false;
        _pressShift = false;
        _dragged = false;
    }

    public void ClearPress()
    {
        _pressPoint = null;
        _pressNode = null;
        _pressControl = false;
        _pressShift = false;
        _dragged = false;
    }

    public SlotPress TakePress()
    {
        var press = new SlotPress
        {
            Node = _pressNode,
            Control = _pressControl,
            Shift = _pressShift,
            Dragged = _dragged
        };
        _pressPoint = null;
        _pressNode = null;
        _dragged = false;
        return press;
    }

    public bool TryMove(SlotNode node, SlotNode? parent)
    {
        if (SamePlace(node, parent))
            return false;

        if (node.IsFolder && parent is not null && LandsInside(node, parent))
            return false;

        var args = new SlotMoveArgs(node, parent);
        Moving?.Invoke(this, args);
        try
        {
            if (!args.Cancel)
                Place(node, parent);
        }
        finally
        {
            Moved?.Invoke(this, args);
        }

        return !args.Cancel;
    }

    private void DragArm(object sender, MouseButtonEventArgs e)
    {
        _pressPoint = null;
        _pressNode = null;
        _dragged = false;
        if (e.ChangedButton != MouseButton.Left || Editing is not null)
            return;

        if (InEditor(e.OriginalSource as DependencyObject) || OnExpander(e.OriginalSource as DependencyObject))
            return;

        var item = HitItem(e.OriginalSource as DependencyObject);
        if (item?.DataContext is not SlotNode node || node.IsPending || node.Id.Length == 0)
            return;

        if (node.IsFolder && node.Name.Trim().Length == 0)
            return;

        var modifiers = Keyboard.Modifiers;
        _pressControl = (modifiers & ModifierKeys.Control) != 0;
        _pressShift = (modifiers & ModifierKeys.Shift) != 0;
        _pressSelected = node.IsSelected;
        _pressPoint = e.GetPosition(this);
        _pressNode = node;
        if (_pressControl || _pressShift)
        {
            e.Handled = true;
            return;
        }

        if (!_pressSelected)
            SelectOnly(node);
    }

    private void DragStart(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _pressPoint is null || _pressNode is null)
            return;

        var point = e.GetPosition(this);
        var start = _pressPoint.Value;
        if (Math.Abs(point.X - start.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(point.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        var node = _pressNode;
        var wasSelected = _pressSelected;
        _pressPoint = null;
        _pressNode = null;
        var nodes = DragNodes(node, wasSelected);
        if (nodes.Count == 0)
            return;

        _dragged = true;
        _dragInside = true;
        _dragPoint = point;
        _drag = new SlotDrag(nodes);
        StartDragScroll();
        try
        {
            DragDrop.DoDragDrop(this, nodes[0].Id, DragDropEffects.Move);
        }
        finally
        {
            StopDragScroll();
            _drag = null;
            _dragInside = false;
            ClearMark();
        }
    }

    private void TreeDragOver(object sender, DragEventArgs e)
    {
        var point = e.GetPosition(this);
        _dragPoint = point;
        _dragInside = true;
        ScrollNearEdge(point);
        var drop = _drag is null ? null : DropAt(point);
        var allowed = _drag is not null
            && drop is not null
            && CanDrop(_drag, drop)
            && (e.AllowedEffects & DragDropEffects.Move) != 0;
        e.Effects = allowed ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
        if (allowed && drop is not null)
            ShowMark(drop);
        else
            ClearMark();
    }

    private void TreeDragScroll(object sender, GiveFeedbackEventArgs e)
    {
        KeepDragInView();
    }

    private void TreeDragLeave(object sender, DragEventArgs e)
    {
        var point = e.GetPosition(this);
        if (point.X >= 0 && point.Y >= 0 && point.X <= ActualWidth && point.Y <= ActualHeight)
            return;

        _dragInside = false;
        ClearMark();
    }

    private void TreeDrop(object sender, DragEventArgs e)
    {
        var drag = _drag;
        var drop = drag is null ? null : DropAt(e.GetPosition(this));
        ClearMark();
        e.Handled = true;
        if (drag is null || drop is null || !CanDrop(drag, drop))
            return;

        foreach (var node in drag.Nodes)
            TryMove(node, drop.Parent);
    }

    private List<SlotNode> DragNodes(SlotNode node, bool wasSelected)
    {
        if (!wasSelected || !node.IsSelected)
        {
            SelectOnly(node);
            return new List<SlotNode> { node };
        }

        var chosen = Marked();
        if (!chosen.Contains(node))
            chosen.Insert(0, node);

        return chosen;
    }

    private List<SlotNode> Marked()
    {
        var chosen = new List<SlotNode>();
        var roots = Roots();
        if (roots is not null)
            CollectMarked(roots, chosen);

        return chosen;
    }

    private static void CollectMarked(IEnumerable nodes, List<SlotNode> chosen)
    {
        foreach (var entry in nodes)
        {
            if (entry is not SlotNode node)
                continue;

            if (node.IsSelected && CanDrag(node))
                chosen.Add(node);

            if (node.ChildItems.Count > 0)
                CollectMarked(node.ChildItems, chosen);
        }
    }

    private static bool CanDrag(SlotNode node)
    {
        if (node.IsPending || node.Id.Length == 0)
            return false;

        return !node.IsFolder || node.Name.Trim().Length > 0;
    }

    private void SelectOnly(SlotNode node)
    {
        var roots = Roots();
        if (roots is not null)
            ClearSelected(roots, node);
        else
            ClearSelected(Items, node);

        node.IsSelected = true;
        NodeSelected?.Invoke(this, new SlotNodeArgs(node));
    }

    private static void ClearSelected(IEnumerable nodes, SlotNode? keep)
    {
        foreach (var entry in nodes)
        {
            if (entry is not SlotNode node)
                continue;

            if (!ReferenceEquals(node, keep))
                node.IsSelected = false;

            if (node.ChildItems.Count > 0)
                ClearSelected(node.ChildItems, keep);
        }
    }

    private SlotDrop? DropAt(Point point)
    {
        var hit = VisualTreeHelper.HitTest(this, point);
        var item = hit is null ? null : HitItem(hit.VisualHit);
        if (item?.DataContext is not SlotNode node)
            return RootDrop();

        var origin = item.TranslatePoint(new Point(0, 0), this);
        var row = RowHeight(item);
        var localY = point.Y - origin.Y;
        if (localY < 0)
            return RootDrop();

        if (node.IsFolder && !node.IsPending && node.Id.Length > 0 && (localY > row || InFolderBody(localY, row)))
        {
            return new SlotDrop
            {
                Parent = node,
                IntoFolder = true,
                Row = item
            };
        }

        if (localY > row)
            return RootDrop();

        var lineY = localY < row / 2 ? origin.Y : origin.Y + row;
        return new SlotDrop
        {
            Parent = node.ParentItem,
            IntoFolder = false,
            MarkX = origin.X,
            MarkY = lineY
        };
    }

    private SlotDrop RootDrop()
    {
        var x = 4.0;
        var y = 4.0;
        if (Items.Count > 0 && ItemContainerGenerator.ContainerFromIndex(0) is TreeViewItem first)
        {
            var origin = first.TranslatePoint(new Point(0, 0), this);
            x = origin.X;
            y = origin.Y;
        }

        TreeViewItem? last = null;
        for (var i = Items.Count - 1; i >= 0; i--)
        {
            if (ItemContainerGenerator.ContainerFromIndex(i) is TreeViewItem item)
            {
                last = item;
                break;
            }
        }

        if (last is not null)
        {
            var origin = last.TranslatePoint(new Point(0, 0), this);
            y = origin.Y + last.ActualHeight;
        }

        return new SlotDrop
        {
            Parent = null,
            IntoFolder = false,
            MarkX = x,
            MarkY = y
        };
    }

    private static bool CanDrop(SlotDrag drag, SlotDrop drop)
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

    private void Place(SlotNode node, SlotNode? parent)
    {
        if (parent is not null && LandsInside(node, parent))
            return;

        Remove(node);
        node.ParentItem = parent;
        var siblings = parent is null ? Roots() : parent.ChildItems;
        if (siblings is null)
            return;

        var index = node.IsFolder ? FolderIndex(siblings) : siblings.Count;
        if (index > siblings.Count)
            index = siblings.Count;

        siblings.Insert(index, node);
        if (parent is null)
            return;

        ExpandNode?.Invoke(this, new SlotNodeArgs(parent));
        var item = ContainerOf(parent);
        if (item is null)
            return;

        item.IsExpanded = true;
        item.UpdateLayout();
        ContainerOf(node)?.BringIntoView();
    }

    private static bool SamePlace(SlotNode node, SlotNode? parent)
    {
        var current = node.ParentItem;
        if (parent is null)
            return current is null;

        return current is not null && current.Id.Length > 0 && current.Id == parent.Id;
    }

    private static bool LandsInside(SlotNode folder, SlotNode target)
    {
        var guard = new HashSet<SlotNode>();
        var current = target;
        while (guard.Add(current))
        {
            if (ReferenceEquals(current, folder))
                return true;

            if (current.ParentItem is not SlotNode parent)
                return false;

            current = parent;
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

    private static bool InFolderBody(double localY, double row)
    {
        if (row <= 8)
            return true;

        var edge = Math.Max(3, row * 0.25);
        return localY > edge && localY < row - edge;
    }

    private static double RowHeight(TreeViewItem item)
    {
        var header = HeaderOf(item, item);
        if (header is not null && header.ActualHeight > 1)
            return header.ActualHeight;

        return item.ActualHeight;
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

    private void ShowMark(SlotDrop drop)
    {
        var layer = AdornerLayer.GetAdornerLayer(this);
        if (layer is null)
            return;

        if (_mark is null)
        {
            _mark = new SlotDragAdorner(this);
            layer.Add(_mark);
        }

        if (drop.IntoFolder && drop.Row is not null)
        {
            var origin = drop.Row.TranslatePoint(new Point(0, 0), this);
            var row = RowHeight(drop.Row);
            var levelX = ChildLevelX(drop.Row);
            _mark.Show(
                new Rect(origin.X, origin.Y, drop.Row.ActualWidth, row),
                levelX,
                origin.Y + row,
                ActualWidth - 2);
            return;
        }

        _mark.Show(null, drop.MarkX, drop.MarkY, ActualWidth - 2);
    }

    private double ChildLevelX(TreeViewItem item)
    {
        if (item.Items.Count > 0 && item.ItemContainerGenerator.ContainerFromIndex(0) is TreeViewItem child)
            return child.TranslatePoint(new Point(0, 0), this).X;

        var header = HeaderOf(item, item);
        if (header is not null)
            return header.TranslatePoint(new Point(0, 0), this).X;

        return item.TranslatePoint(new Point(0, 0), this).X;
    }

    private void ClearMark()
    {
        if (_mark is null)
            return;

        var layer = AdornerLayer.GetAdornerLayer(this);
        layer?.Remove(_mark);
        _mark = null;
    }

    private bool ScrollNearEdge(Point point)
    {
        if (point.Y < 0 || point.Y > ActualHeight || ActualHeight <= 0)
            return false;

        var viewer = FindScroll(this);
        if (viewer is null || viewer.ScrollableHeight <= 0)
            return false;

        var band = 24.0;
        if (ActualHeight < 48)
            band = ActualHeight / 4;

        if (band < 4)
            return false;

        var now = Environment.TickCount;
        if (unchecked(now - _scrollTick) < 40)
            return false;

        if (point.Y < band)
        {
            if (viewer.VerticalOffset <= 0)
                return false;

            _scrollTick = now;
            viewer.LineUp();
            UpdateLayout();
            return true;
        }

        if (point.Y > ActualHeight - band)
        {
            if (viewer.VerticalOffset >= viewer.ScrollableHeight)
                return false;

            _scrollTick = now;
            viewer.LineDown();
            UpdateLayout();
            return true;
        }

        return false;
    }

    private void StartDragScroll()
    {
        if (_scrollTimer is null)
        {
            _scrollTimer = new DispatcherTimer(DispatcherPriority.Input)
            {
                Interval = TimeSpan.FromMilliseconds(50)
            };
            _scrollTimer.Tick += ScrollTick;
        }

        _scrollTimer.Start();
    }

    private void StopDragScroll()
    {
        _scrollTimer?.Stop();
    }

    private void ScrollTick(object? sender, EventArgs e)
    {
        KeepDragInView();
    }

    private void KeepDragInView()
    {
        var drag = _drag;
        if (drag is null || !_dragInside)
            return;

        if (!ScrollNearEdge(_dragPoint))
            return;

        var drop = DropAt(_dragPoint);
        if (drop is not null && CanDrop(drag, drop))
            ShowMark(drop);
        else
            ClearMark();
    }

    private static ScrollViewer? FindScroll(DependencyObject parent)
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is ScrollViewer viewer)
                return viewer;

            var nested = FindScroll(child);
            if (nested is not null)
                return nested;
        }

        return null;
    }

    private sealed class SlotDrag
    {
        public SlotDrag(IReadOnlyList<SlotNode> nodes)
        {
            Nodes = nodes;
        }

        public IReadOnlyList<SlotNode> Nodes { get; }
    }

    private sealed class SlotDrop
    {
        public SlotNode? Parent { get; init; }

        public bool IntoFolder { get; init; }

        public TreeViewItem? Row { get; init; }

        public double MarkX { get; init; }

        public double MarkY { get; init; }
    }

    private sealed class SlotDragAdorner : Adorner
    {
        private Rect _highlight;

        private bool _showHighlight;

        private double _markX;

        private double _markY;

        private double _markRight;

        private bool _showMark;

        public SlotDragAdorner(UIElement adorned)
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
