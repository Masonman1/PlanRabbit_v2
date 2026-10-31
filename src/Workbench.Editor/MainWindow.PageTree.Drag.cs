using System.Collections.ObjectModel;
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
    private Point? _pageTreePress;

    private PageTreeNode? _pageTreePressNode;

    private PageTreeDrag? _pageTreeDrag;

    private PageTreeDragAdorner? _pageTreeMark;

    private bool _pageTreePressControl;

    private bool _pageTreePressShift;

    private bool _pageTreePressSelected;

    private bool _pageTreeDragged;

    private bool _pageTreeDragInside;

    private Point _pageTreeDragPoint;

    private int _pageTreeScrollTick;

    private DispatcherTimer? _pageTreeScrollTimer;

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

    private void PageTreeDragArm(object sender, MouseButtonEventArgs e)
    {
        _pageTreePress = null;
        _pageTreePressNode = null;
        _pageTreeDragged = false;
        if (e.ChangedButton != MouseButton.Left || _pageTreeEdit is not null)
            return;

        if (InEditor(e.OriginalSource as DependencyObject) || OnExpander(e.OriginalSource as DependencyObject))
            return;

        var item = HitFolder(e.OriginalSource as DependencyObject);
        if (item?.DataContext is not PageTreeNode node || node.IsPending || node.Id.Length == 0)
            return;

        if (node.IsFolder && node.Name.Trim().Length == 0)
            return;

        var modifiers = Keyboard.Modifiers;
        _pageTreePressControl = (modifiers & ModifierKeys.Control) != 0;
        _pageTreePressShift = (modifiers & ModifierKeys.Shift) != 0;
        _pageTreePressSelected = node.IsSelected;
        _pageTreePress = e.GetPosition(PageTree);
        _pageTreePressNode = node;
        if (_pageTreePressControl || _pageTreePressShift)
        {
            e.Handled = true;
            return;
        }

        if (!_pageTreePressSelected)
            SelectOnly(node);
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

        var node = _pageTreePressNode;
        var wasSelected = _pageTreePressSelected;
        _pageTreePress = null;
        _pageTreePressNode = null;
        var nodes = DragNodes(node, wasSelected);
        if (nodes.Count == 0)
            return;

        _pageTreeDragged = true;
        _pageTreeDragInside = true;
        _pageTreeDragPoint = point;
        _pageTreeDrag = new PageTreeDrag(nodes);
        StartDragScroll();
        try
        {
            DragDrop.DoDragDrop(PageTree, nodes[0].Id, DragDropEffects.Move);
        }
        finally
        {
            StopDragScroll();
            _pageTreeDrag = null;
            _pageTreeDragInside = false;
            ClearDragMark();
        }
    }

    private void PageTreeDragOver(object sender, DragEventArgs e)
    {
        var point = e.GetPosition(PageTree);
        _pageTreeDragPoint = point;
        _pageTreeDragInside = true;
        ScrollNearEdge(point);
        var drop = _pageTreeDrag is null ? null : DropAt(point);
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

    private void PageTreeDragScroll(object sender, GiveFeedbackEventArgs e)
    {
        KeepDragInView();
    }

    private void PageTreeDragLeave(object sender, DragEventArgs e)
    {
        var point = e.GetPosition(PageTree);
        if (point.X >= 0
            && point.Y >= 0
            && point.X <= PageTree.ActualWidth
            && point.Y <= PageTree.ActualHeight)
            return;

        _pageTreeDragInside = false;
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

    private List<PageTreeNode> DragNodes(PageTreeNode node, bool wasSelected)
    {
        if (!wasSelected || !node.IsSelected)
        {
            SelectOnly(node);
            return new List<PageTreeNode> { node };
        }

        var chosen = new List<PageTreeNode>();
        if (PageTree.ItemsSource is IEnumerable<PageTreeNode> roots)
            CollectMarked(roots, chosen);

        if (!chosen.Contains(node))
            chosen.Insert(0, node);

        return chosen;
    }

    private static void CollectMarked(IEnumerable<PageTreeNode> nodes, List<PageTreeNode> chosen)
    {
        foreach (var node in nodes)
        {
            if (node.IsSelected && CanDrag(node))
                chosen.Add(node);

            if (node.Children.Count > 0)
                CollectMarked(node.Children, chosen);
        }
    }

    private static bool CanDrag(PageTreeNode node)
    {
        if (node.IsPending || node.Id.Length == 0)
            return false;

        return !node.IsFolder || node.Name.Trim().Length > 0;
    }

    private bool ScrollNearEdge(Point point)
    {
        if (point.Y < 0 || point.Y > PageTree.ActualHeight || PageTree.ActualHeight <= 0)
            return false;

        var viewer = PageTreeScroll();
        if (viewer is null || viewer.ScrollableHeight <= 0)
            return false;

        var band = 24.0;
        if (PageTree.ActualHeight < 48)
            band = PageTree.ActualHeight / 4;

        if (band < 4)
            return false;

        var now = Environment.TickCount;
        if (unchecked(now - _pageTreeScrollTick) < 40)
            return false;

        if (point.Y < band)
        {
            if (viewer.VerticalOffset <= 0)
                return false;

            _pageTreeScrollTick = now;
            viewer.LineUp();
            PageTree.UpdateLayout();
            return true;
        }

        if (point.Y > PageTree.ActualHeight - band)
        {
            if (viewer.VerticalOffset >= viewer.ScrollableHeight)
                return false;

            _pageTreeScrollTick = now;
            viewer.LineDown();
            PageTree.UpdateLayout();
            return true;
        }

        return false;
    }

    private void StartDragScroll()
    {
        if (_pageTreeScrollTimer is null)
        {
            _pageTreeScrollTimer = new DispatcherTimer(DispatcherPriority.Input)
            {
                Interval = TimeSpan.FromMilliseconds(50)
            };
            _pageTreeScrollTimer.Tick += PageTreeScrollTick;
        }

        _pageTreeScrollTimer.Start();
    }

    private void StopDragScroll()
    {
        _pageTreeScrollTimer?.Stop();
    }

    private void PageTreeScrollTick(object? sender, EventArgs e)
    {
        KeepDragInView();
    }

    private void KeepDragInView()
    {
        var drag = _pageTreeDrag;
        if (drag is null || !_pageTreeDragInside)
            return;

        if (!ScrollNearEdge(_pageTreeDragPoint))
            return;

        var drop = DropAt(_pageTreeDragPoint);
        if (CanDrop(drag, drop))
            ShowDragMark(drop);
        else
            ClearDragMark();
    }

    private ScrollViewer? PageTreeScroll()
    {
        return FindScroll(PageTree);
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
