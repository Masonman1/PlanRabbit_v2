using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Workbench.Editor;

public partial class SlotTreeView : TreeView
{
    public static readonly DependencyProperty IsHotProperty = DependencyProperty.RegisterAttached(
        "IsHot",
        typeof(bool),
        typeof(SlotTreeView),
        new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty ShowOnHoverProperty = DependencyProperty.RegisterAttached(
        "ShowOnHover",
        typeof(bool),
        typeof(SlotTreeView),
        new FrameworkPropertyMetadata(false));

    private readonly HashSet<Border> _hooked = new();

    private readonly HashSet<Border> _rows = new();

    private Border? _hot;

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

    public SlotTreeView()
    {
        InitializeComponent();
        PreviewMouseMove += DragStart;
        Loaded += PaintBrushes;
    }

    public event EventHandler<SlotRowArgs>? RowReady;

    public event EventHandler<SlotMoveArgs>? Moving;

    public event EventHandler<SlotMoveArgs>? Moved;

    public event EventHandler<SlotFolderCommit>? FolderCommit;

    public event EventHandler<SlotNodeArgs>? NodeSelected;

    public event EventHandler<SlotNodeArgs>? ExpandNode;

    public Func<SlotNode>? FolderFactory { get; set; }

    public SlotNode? Editing { get; private set; }

    public SlotNode? PressedNode => _pressNode;

    public static bool GetIsHot(DependencyObject element)
    {
        return (bool)element.GetValue(IsHotProperty);
    }

    public static void SetIsHot(DependencyObject element, bool value)
    {
        element.SetValue(IsHotProperty, value);
    }

    public static bool GetShowOnHover(DependencyObject element)
    {
        return (bool)element.GetValue(ShowOnHoverProperty);
    }

    public static void SetShowOnHover(DependencyObject element, bool value)
    {
        element.SetValue(ShowOnHoverProperty, value);
    }

    public static T? NamedChild<T>(DependencyObject parent, string name) where T : FrameworkElement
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

    public static void FitSlot(Canvas slot, Border row)
    {
        if (slot.Children.Count != 1 || slot.Children[0] is not FrameworkElement mark)
            return;

        mark.Width = 16;
        mark.Height = 16;
        Canvas.SetLeft(mark, 0);
        var height = slot.Height;
        if (double.IsNaN(height) || height <= 0)
            height = row.ActualHeight;

        var top = height > 16 ? (height - 16) / 2 : 0;
        Canvas.SetTop(mark, top);
    }

    public void BeginFolder(SlotNode? parent)
    {
        if (Editing is not null)
            return;

        var roots = Roots();
        if (roots is null)
            return;

        if (parent is not null && (!parent.IsFolder || parent.IsPending || parent.Id.Length == 0))
            return;

        var node = FolderFactory?.Invoke() ?? new SlotItem { Folder = true };
        node.IsPending = true;
        node.IsEditing = true;
        node.EditText = "";
        node.ParentItem = parent;
        if (parent is not null)
        {
            ExpandNode?.Invoke(this, new SlotNodeArgs(parent));
            var parentItem = ContainerOf(parent);
            if (parentItem is not null)
            {
                parentItem.IsExpanded = true;
                parentItem.UpdateLayout();
            }
        }

        var siblings = parent is null ? roots : parent.ChildItems;
        siblings.Insert(FolderIndex(siblings), node);
        Editing = node;
        UpdateLayout();
        ArmEditor(node);
    }

    public void BeginRename(SlotNode node)
    {
        if (!node.IsFolder)
            return;

        if (Editing is not null && !ReferenceEquals(Editing, node))
            return;

        if (!node.IsPending)
            node.EditText = node.Name;

        node.IsEditing = true;
        Editing = node;
        UpdateLayout();
        ArmEditor(node);
    }

    public void ClearEdit()
    {
        Editing = null;
    }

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

    public TreeViewItem? ContainerOf(SlotNode target)
    {
        return ContainerOf(this, target);
    }

    public TreeViewItem? HitItem(DependencyObject? start)
    {
        var current = start;
        while (current is not null)
        {
            if (current is TreeViewItem item)
                return item;

            current = NextVisual(current);
        }

        return null;
    }

    private void PaintBrushes(object sender, RoutedEventArgs e)
    {
        Resources[SystemColors.HighlightBrushKey] = new SolidColorBrush(Colors.Transparent);
        Resources[SystemColors.InactiveSelectionHighlightBrushKey] = new SolidColorBrush(Colors.Transparent);
        Resources[SystemColors.HighlightTextBrushKey] = new SolidColorBrush(SystemColors.ControlTextColor);
        Resources[SystemColors.InactiveSelectionHighlightTextBrushKey] = new SolidColorBrush(SystemColors.ControlTextColor);
    }

    private void RowLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Border row)
            return;

        if (_hooked.Add(row))
            row.DataContextChanged += RowContext;

        PrepareRow(row);
    }

    private void RowContext(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is Border row)
            PrepareRow(row);
    }

    private void PrepareRow(Border row)
    {
        RowReady?.Invoke(this, new SlotRowArgs(row));
        WatchRow(row);
    }

    private void WatchRow(Border row)
    {
        if (!_rows.Add(row))
        {
            Pin(row);
            AlignRow(row);
            return;
        }

        EventHandler? align = null;
        RoutedEventHandler? unload = null;
        align = (_, _) =>
        {
            Pin(row);
            if (align is null || !AlignRow(row))
                return;

            row.LayoutUpdated -= align;
        };
        unload = (_, _) =>
        {
            if (align is not null)
                row.LayoutUpdated -= align;

            row.Unloaded -= unload;
            _rows.Remove(row);
            if (!ReferenceEquals(_hot, row))
                return;

            SetIsHot(row, false);
            _hot = null;
        };
        row.Unloaded += unload;
        row.LayoutUpdated += align;
        Pin(row);
        if (AlignRow(row))
            row.LayoutUpdated -= align;
    }

    private void TreeHover(object sender, MouseEventArgs e)
    {
        if (e.RoutedEvent == Mouse.MouseLeaveEvent)
        {
            SetHot(null);
            return;
        }

        SetHot(RowAt(e.GetPosition(this)));
    }

    private void SetHot(Border? row)
    {
        if (ReferenceEquals(_hot, row))
            return;

        var previous = _hot;
        _hot = row;
        ApplyHot(previous, false);
        ApplyHot(row, true);
    }

    private void ApplyHot(Border? row, bool hot)
    {
        if (row is null)
            return;

        SetIsHot(row, hot);
        var slot = NamedChild<Canvas>(row, "NodeSlot");
        if (slot is null)
            return;

        var hover = false;
        foreach (UIElement child in slot.Children)
        {
            if (!GetShowOnHover(child))
                continue;

            hover = true;
            child.Visibility = hot ? Visibility.Visible : Visibility.Collapsed;
        }

        if (!hover)
            return;

        if (hot)
            AlignRow(row);

        slot.IsHitTestVisible = hot;
    }

    private Border? RowAt(Point point)
    {
        Border? found = null;
        var foundTop = double.NegativeInfinity;
        foreach (var row in _rows)
        {
            if (!RowContains(row, point, out var top))
                continue;

            if (found is not null && top < foundTop)
                continue;

            found = row;
            foundTop = top;
        }

        return found;
    }

    private bool RowContains(Border row, Point point, out double top)
    {
        top = 0;
        if (!row.IsVisible || row.ActualHeight <= 0 || row.ActualWidth <= 0)
            return false;

        if (PresentationSource.FromVisual(row) is null)
            return false;

        var origin = row.TranslatePoint(new Point(0, 0), this);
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
            var slotOrigin = slot.TranslatePoint(new Point(0, 0), this);
            left = Math.Min(left, slotOrigin.X);
            right = Math.Max(right, slotOrigin.X + slot.ActualWidth);
        }

        return point.X >= left && point.X < right;
    }

    private static void Pin(Border row)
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
    }

    private static bool AlignRow(Border row)
    {
        var slot = NamedChild<Canvas>(row, "NodeSlot");
        var item = Ancestor<TreeViewItem>(row);
        if (slot is null || item is null || row.ActualHeight <= 0)
            return false;

        var parent = Ancestor<TreeViewItem>(item);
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

        FitSlot(slot, row);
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

    private static T? Ancestor<T>(DependencyObject start) where T : DependencyObject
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

    private void EditVisible(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBox box || !box.IsVisible)
            return;

        box.Focus();
        box.SelectAll();
    }

    private void EditKey(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box || box.DataContext is not SlotNode node)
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

    private void CommitEdit(SlotNode node)
    {
        if (!node.IsFolder || !node.IsEditing)
            return;

        var name = (node.EditText ?? "").Trim();
        if (name.Length == 0)
            return;

        var args = new SlotFolderCommit(node, name);
        FolderCommit?.Invoke(this, args);
        if (args.Cancel)
            return;

        if (args.Id.Length > 0)
            node.Id = args.Id;
        else if (node.Id.Length == 0)
            node.Id = Guid.NewGuid().ToString("N");

        node.IsPending = false;
        node.Name = name;
        node.IsEditing = false;
        if (ReferenceEquals(Editing, node))
            Editing = null;
    }

    private void CancelEdit(SlotNode node)
    {
        if (node.IsPending)
            Remove(node);
        else
        {
            node.EditText = node.Name;
            node.IsEditing = false;
        }

        if (ReferenceEquals(Editing, node))
            Editing = null;
    }

    private void ArmEditor(SlotNode node)
    {
        FocusEditor(node);
        Dispatcher.BeginInvoke(new Action(() => FocusEditor(node)), DispatcherPriority.Loaded);
    }

    private void FocusEditor(SlotNode node)
    {
        ExpandNode?.Invoke(this, new SlotNodeArgs(node));
        UpdateLayout();
        var item = ContainerOf(node);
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

    private void Remove(SlotNode node)
    {
        if (node.ParentItem is SlotNode parent)
            parent.ChildItems.Remove(node);
        else
            Roots()?.Remove(node);

        node.ParentItem = null;
    }

    private IList? Roots()
    {
        if (ItemsSource is IList list)
            return list;

        if (ItemsSource is not null)
            return null;

        return Items;
    }

    private static int FolderIndex(IList siblings)
    {
        var index = 0;
        while (index < siblings.Count && siblings[index] is SlotNode node && node.IsFolder)
            index++;

        return index;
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

    private static TreeViewItem? ContainerOf(ItemsControl parent, SlotNode target)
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

public abstract class SlotNode : INotifyPropertyChanged
{
    private string _name = "";

    private string _editText = "";

    private bool _isEditing;

    private bool _isSelected;

    private bool _searchShown = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    public abstract bool IsFolder { get; }

    public abstract IList ChildItems { get; }

    public abstract SlotNode? ParentItem { get; set; }

    public bool IsPending { get; set; }

    public string Id { get; set; } = "";

    public object? Tag { get; set; }

    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
                return;

            _name = value;
            Changed(nameof(Name));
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
            Changed(nameof(EditText));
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
            Changed(nameof(IsEditing));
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
            Changed(nameof(IsSelected));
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
            Changed(nameof(SearchShown));
        }
    }

    private void Changed(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public sealed class SlotItem : SlotNode
{
    public ObservableCollection<SlotItem> Children { get; } = new();

    public SlotItem? Parent { get; set; }

    public bool Folder { get; set; }

    public override bool IsFolder => Folder;

    public override IList ChildItems => Children;

    public override SlotNode? ParentItem
    {
        get => Parent;
        set => Parent = value as SlotItem;
    }
}

public readonly struct SlotPress
{
    public SlotNode? Node { get; init; }

    public bool Control { get; init; }

    public bool Shift { get; init; }

    public bool Dragged { get; init; }
}

public sealed class SlotRowArgs : EventArgs
{
    public SlotRowArgs(Border row)
    {
        Row = row;
    }

    public Border Row { get; }
}

public sealed class SlotMoveArgs : EventArgs
{
    public SlotMoveArgs(SlotNode node, SlotNode? parent)
    {
        Node = node;
        Parent = parent;
    }

    public SlotNode Node { get; }

    public SlotNode? Parent { get; }

    public bool Cancel { get; set; }
}

public sealed class SlotFolderCommit : EventArgs
{
    public SlotFolderCommit(SlotNode node, string name)
    {
        Node = node;
        Name = name;
    }

    public SlotNode Node { get; }

    public string Name { get; }

    public string Id { get; set; } = "";

    public bool Cancel { get; set; }
}

public sealed class SlotNodeArgs : EventArgs
{
    public SlotNodeArgs(SlotNode node)
    {
        Node = node;
    }

    public SlotNode Node { get; }
}
