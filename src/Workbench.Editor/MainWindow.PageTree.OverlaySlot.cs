using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Workbench.Editor;

public partial class MainWindow
{
    private const int ChildColumnScale = 0;

    private const int ChildColumnIcon = 1;

    private const int ChildColumnName = 2;

    private const int ChildColumnTotal = 3;

    private const int ChildColumnColor = 4;

    private const int ChildColumnVisible = 5;

    private const string ChildScaleGroup = "ChildScale";

    private const string ChildIconGroup = "ChildIcon";

    private const string ChildTotalGroup = "ChildTotal";

    private const string ChildColorGroup = "ChildColor";

    private const string ChildVisibleGroup = "ChildVisible";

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
        {
            if (AlignTreeRow(row))
                ShowSlotButton(row);
            return;
        }

        EventHandler? align = null;
        RoutedEventHandler? unload = null;
        align = (_, _) =>
        {
            if (align is null || !AlignTreeRow(row))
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
        if (AlignTreeRow(row))
        {
            row.LayoutUpdated -= align;
            ShowSlotButton(row);
        }
    }

    private static bool AlignTreeRow(Border row)
    {
        if (row.DataContext is PageTreeNode node
            && node.Kind is PageTreeKind.Overlay or PageTreeKind.Instance)
            return FitChildMarks(row);

        return AlignNodeSlot(row);
    }

    private void FillTreeRow(Border row)
    {
        if (row.DataContext is not PageTreeNode node)
            return;

        if (node.Kind is not (PageTreeKind.Overlay or PageTreeKind.Instance))
            return;

        if (row.Child is not Grid host || ChildColumnsReady(host))
            return;

        if (node.Kind == PageTreeKind.Overlay)
            FillOverlayColumns(row, host, node);
        else
            FillInstanceColumns(row, host, node);
    }

    private void FillOverlayColumns(Border row, Grid host, PageTreeNode node)
    {
        if (!_overlayNodes.TryGetValue(node, out var overlay) || !UseChildColumns(host))
            return;

        var scale = new Button
        {
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
            Visibility = Visibility.Hidden,
            Tag = node
        };
        scale.Click += OverlayScaleRowClick;
        Grid.SetColumn(scale, ChildColumnScale);
        host.Children.Add(scale);
        node.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(PageTreeNode.IsSelected))
                ShowOverlayScale(scale, row, node);
        };
        row.PreviewMouseLeftButtonDown += OnOverlayRowDown;

        AddChildTotal(host, "");
        overlay.Swatch = AddChildSwatch(host, node, overlay.Color, OverlayColorClick);
        AddChildVisible(host, node, overlay.Visible, OverlayVisibleClick);
    }

    private void FillInstanceColumns(Border row, Grid host, PageTreeNode node)
    {
        if (!_instanceNodes.TryGetValue(node, out var instance) || !UseChildColumns(host))
            return;

        var circle = new Ellipse
        {
            Tag = node,
            Fill = InstanceStartBrush,
            IsHitTestVisible = true,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        circle.AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnInstanceCircleClick), true);
        Grid.SetColumn(circle, ChildColumnScale);
        host.Children.Add(circle);
        instance.Circle = circle;
        row.PreviewMouseLeftButtonDown += OnInstanceRowDown;

        instance.Total = AddChildTotal(host, "");
        var color = instance.Instance?.Color ?? "";
        instance.Swatch = AddChildSwatch(host, node, color, InstanceColorClick);
        instance.ShownColor = color;
        instance.VisibleToggle = AddChildVisible(host, node, instance.Visible, InstanceVisibleClick);
        if (instance.Instance is not null)
            ApplyInstanceFace(node, instance);
    }

    private bool UseChildColumns(Grid host)
    {
        var label = NamedChild<TextBlock>(host, "NodeLabel");
        if (label?.Parent is not Grid nameCell || ReferenceEquals(nameCell, host))
            return false;

        Grid.SetIsSharedSizeScope(PageTree, true);
        host.Children.Remove(nameCell);
        host.Children.Clear();
        host.ColumnDefinitions.Clear();
        host.ColumnDefinitions.Add(AutoColumn(ChildScaleGroup));
        host.ColumnDefinitions.Add(AutoColumn(ChildIconGroup));
        host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        host.ColumnDefinitions.Add(AutoColumn(ChildTotalGroup));
        host.ColumnDefinitions.Add(AutoColumn(ChildColorGroup));
        host.ColumnDefinitions.Add(AutoColumn(ChildVisibleGroup));
        host.HorizontalAlignment = HorizontalAlignment.Stretch;

        var icon = new Border
        {
            Background = Brushes.Transparent,
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(icon, ChildColumnIcon);
        host.Children.Add(icon);

        Grid.SetColumn(nameCell, ChildColumnName);
        nameCell.HorizontalAlignment = HorizontalAlignment.Stretch;
        host.Children.Add(nameCell);
        return true;
    }

    private static bool ChildColumnsReady(Grid host)
    {
        return host.ColumnDefinitions.Count == 6
            && host.ColumnDefinitions[ChildColumnScale].SharedSizeGroup == ChildScaleGroup
            && host.ColumnDefinitions[ChildColumnIcon].SharedSizeGroup == ChildIconGroup
            && host.ColumnDefinitions[ChildColumnTotal].SharedSizeGroup == ChildTotalGroup
            && host.ColumnDefinitions[ChildColumnColor].SharedSizeGroup == ChildColorGroup
            && host.ColumnDefinitions[ChildColumnVisible].SharedSizeGroup == ChildVisibleGroup;
    }

    private static bool FitChildMarks(Border row)
    {
        if (row.Child is not Grid grid || !ChildColumnsReady(grid))
            return false;

        var label = NamedChild<TextBlock>(row, "NodeLabel");
        if (label is null || label.ActualHeight <= 0)
            return false;

        var side = label.ActualHeight;
        foreach (UIElement child in grid.Children)
        {
            if (child is not FrameworkElement mark || Grid.GetColumn(mark) != ChildColumnScale)
                continue;

            if (mark.Width == side && mark.Height == side)
                continue;

            mark.Width = side;
            mark.Height = side;
        }

        return true;
    }

    private static ColumnDefinition AutoColumn(string group)
    {
        return new ColumnDefinition
        {
            Width = GridLength.Auto,
            SharedSizeGroup = group
        };
    }

    private static TextBlock AddChildTotal(Grid host, string text)
    {
        var total = new TextBlock
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(total, ChildColumnTotal);
        host.Children.Add(total);
        return total;
    }

    private static Button AddChildSwatch(Grid host, PageTreeNode node, string color, RoutedEventHandler click)
    {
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
            Background = OverlaySwatchBrush(color),
            VerticalAlignment = VerticalAlignment.Center,
            Tag = node
        };
        swatch.Click += click;
        Grid.SetColumn(swatch, ChildColumnColor);
        host.Children.Add(swatch);
        return swatch;
    }

    private static ToggleButton AddChildVisible(Grid host, PageTreeNode node, bool visible, RoutedEventHandler click)
    {
        var toggle = new ToggleButton
        {
            Content = "Visible",
            Margin = new Thickness(0),
            Padding = new Thickness(4, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsChecked = visible,
            Tag = node
        };
        toggle.Click += click;
        Grid.SetColumn(toggle, ChildColumnVisible);
        host.Children.Add(toggle);
        return toggle;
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
