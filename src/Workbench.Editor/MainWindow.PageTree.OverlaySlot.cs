using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Workbench.Editor;

public partial class MainWindow
{
    private const double NodeSlotPad = 2;

    private readonly HashSet<Border> _nodeSlotWatch = new();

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
        EnsureInstanceTree();
        FillTreeRow(row);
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

    private void FillTreeRow(Border row)
    {
        if (row.DataContext is not PageTreeNode node)
            return;

        switch (node.Kind)
        {
            case PageTreeKind.Overlay:
            {
                var overlayRight = NamedChild<StackPanel>(row, "NodeRight");
                var cluster = NamedChild<Grid>(row, "NodeCluster");
                if (overlayRight is null || cluster is null || row.Child is not Grid || overlayRight.Children.Count > 0)
                    return;

                if (!_overlayNodes.TryGetValue(node, out var overlay))
                    return;

                var overlaySlot = NamedChild<Canvas>(row, "NodeSlot");
                if (overlaySlot is null)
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
                overlaySlot.Children.Add(scale);
                FitSlotButton(overlaySlot, row);

                node.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(PageTreeNode.IsSelected))
                        ShowOverlayScale(scale, row, node);
                };
                row.PreviewMouseLeftButtonDown += OnOverlayRowDown;
                if (overlaySlot.Tag is double)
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
                    Background = OverlaySwatchBrush(overlay.Color),
                    VerticalAlignment = VerticalAlignment.Center,
                    Tag = node
                };
                swatch.Click += OverlayColorClick;
                overlay.Swatch = swatch;
                overlayRight.Children.Add(swatch);

                var toggle = new ToggleButton
                {
                    Content = "Visible",
                    Margin = new Thickness(0),
                    Padding = new Thickness(4, 0, 4, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    IsChecked = overlay.Visible,
                    Tag = node
                };
                toggle.Click += OverlayVisibleClick;
                overlayRight.Children.Add(toggle);
                break;
            }

            case PageTreeKind.Instance:
            {
                if (!_instanceNodes.TryGetValue(node, out var instance))
                    return;

                var slot = NamedChild<Canvas>(row, "NodeSlot");
                var right = NamedChild<StackPanel>(row, "NodeRight");
                if (slot is null || right is null)
                    return;

                if (instance.Circle is null)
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
                    instance.Circle = circle;
                    row.PreviewMouseLeftButtonDown += OnInstanceRowDown;
                    FitSlotButton(slot, row);
                }

                slot.IsHitTestVisible = true;

                if (instance.Total is null)
                {
                    if (right.Children.Count > 0)
                        return;

                    instance.Total = new TextBlock
                    {
                        Margin = new Thickness(8, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    right.Children.Add(instance.Total);
                }

                if (instance.Instance is not null)
                    ApplyInstanceFace(node, instance);
                break;
            }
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
        if (slot.Children.Count != 1 || slot.Children[0] is not FrameworkElement mark)
            return;

        var width = Math.Max(0, slot.Width - NodeSlotPad * 2);
        var height = Math.Max(0, row.ActualHeight - NodeSlotPad * 2);
        if (mark is Ellipse)
        {
            mark.IsHitTestVisible = true;
            slot.IsHitTestVisible = true;
            var diameter = Math.Min(width, height);
            mark.Width = diameter;
            mark.Height = diameter;
            Canvas.SetLeft(mark, NodeSlotPad + (width - diameter) / 2);
            Canvas.SetTop(mark, NodeSlotPad + (height - diameter) / 2);
            return;
        }

        if (mark is not Button)
            return;

        mark.Width = width;
        mark.Height = height;
        Canvas.SetLeft(mark, NodeSlotPad);
        Canvas.SetTop(mark, NodeSlotPad);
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
}
