using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class MainWindow
{
    private const int ChildColumnIcon = 0;

    private const int ChildColumnName = 1;

    private const int ChildColumnTotal = 2;

    private const int ChildColumnColor = 3;

    private const int ChildColumnVisible = 4;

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
            if (AlignNodeSlot(row))
                ShowSlotButton(row);
            return;
        }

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
        if (!_overlayNodes.TryGetValue(node, out var overlay))
            return;

        var slot = NamedChild<Canvas>(host, "NodeSlot");
        var shared = UseChildColumns(host, "Overlay16.png");
        if (slot is null || shared is null)
            return;

        var scale = new Button
        {
            Width = 16,
            Height = 16,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            BorderBrush = Brushes.Transparent,
            Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
            Visibility = Visibility.Collapsed,
            Content = ListRowFormat.Icon("ScaledPage16.png"),
            Style = ListRowFormat.PlainButton,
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

        AddChildTotal(shared, "");
        overlay.Swatch = AddChildSwatch(shared, node, overlay.Color, OverlayColorClick);
        AddChildVisible(shared, node, overlay.Visible, OverlayVisibleClick);
    }

    private void FillInstanceColumns(Border row, Grid host, PageTreeNode node)
    {
        if (!_instanceNodes.TryGetValue(node, out var instance))
            return;

        var slot = NamedChild<Canvas>(host, "NodeSlot");
        var shared = UseChildColumns(host, "Linear16.png");
        if (slot is null || shared is null)
            return;

        var mark = ListRowFormat.Icon("OnOffGreen16.png");
        mark.Tag = node;
        mark.IsHitTestVisible = true;
        mark.HorizontalAlignment = HorizontalAlignment.Left;
        mark.AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnInstanceStartStopClick), true);
        slot.Children.Add(mark);
        instance.StartStop = mark;
        row.PreviewMouseLeftButtonDown += OnInstanceRowDown;
        FitSlotButton(slot, row);
        slot.IsHitTestVisible = true;

        instance.Total = AddChildTotal(shared, "");
        var color = instance.Instance?.Color ?? "";
        instance.Swatch = AddChildSwatch(shared, node, color, InstanceColorClick);
        instance.ShownColor = color;
        instance.VisibleToggle = AddChildVisible(shared, node, instance.Visible, InstanceVisibleClick);
        if (instance.Instance is not null)
            ApplyInstanceFace(node, instance);
    }

    private Grid? UseChildColumns(Grid host, string iconFile)
    {
        var ready = ChildColumnGrid(host);
        if (ready is not null)
            return ready;

        var label = NamedChild<TextBlock>(host, "NodeLabel");
        if (label?.Parent is not Grid nameCell || ReferenceEquals(nameCell, host))
            return null;

        if (NamedChild<Canvas>(host, "NodeSlot") is null)
            return null;

        Grid.SetIsSharedSizeScope(PageTree, true);
        host.Children.Remove(nameCell);
        var cluster = NamedChild<Grid>(host, "NodeCluster");
        if (cluster is not null)
            host.Children.Remove(cluster);

        var shared = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center
        };
        shared.ColumnDefinitions.Add(AutoColumn(ChildIconGroup));
        shared.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        shared.ColumnDefinitions.Add(AutoColumn(ChildTotalGroup));
        shared.ColumnDefinitions.Add(FaceColumn(ChildColorGroup));
        shared.ColumnDefinitions.Add(FaceColumn(ChildVisibleGroup));
        Grid.SetColumn(shared, 1);
        host.Children.Add(shared);

        var icon = new Border
        {
            Background = Brushes.Transparent,
            IsHitTestVisible = false,
            Margin = new Thickness(0, 0, 4, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = ListRowFormat.Icon(iconFile)
        };
        Grid.SetColumn(icon, ChildColumnIcon);
        shared.Children.Add(icon);

        Grid.SetColumn(nameCell, ChildColumnName);
        nameCell.HorizontalAlignment = HorizontalAlignment.Stretch;
        shared.Children.Add(nameCell);
        return shared;
    }

    private static bool ChildColumnsReady(Grid host)
    {
        return ChildColumnGrid(host) is not null;
    }

    private static Grid? ChildColumnGrid(Grid host)
    {
        foreach (UIElement child in host.Children)
        {
            if (child is not Grid grid || grid.ColumnDefinitions.Count != 5)
                continue;

            var face = new GridLength(PageFaceGap + PageFaceButton);
            if (grid.ColumnDefinitions[ChildColumnIcon].SharedSizeGroup == ChildIconGroup
                && grid.ColumnDefinitions[ChildColumnTotal].SharedSizeGroup == ChildTotalGroup
                && grid.ColumnDefinitions[ChildColumnColor].SharedSizeGroup == ChildColorGroup
                && grid.ColumnDefinitions[ChildColumnColor].Width == face
                && grid.ColumnDefinitions[ChildColumnVisible].SharedSizeGroup == ChildVisibleGroup
                && grid.ColumnDefinitions[ChildColumnVisible].Width == face)
                return grid;
        }

        return null;
    }

    private static ColumnDefinition AutoColumn(string group)
    {
        return new ColumnDefinition
        {
            Width = GridLength.Auto,
            SharedSizeGroup = group
        };
    }

    private static ColumnDefinition FaceColumn(string group)
    {
        return new ColumnDefinition
        {
            Width = new GridLength(PageFaceGap + PageFaceButton),
            SharedSizeGroup = group
        };
    }

    private static TextBlock AddChildTotal(Grid host, string text)
    {
        var total = new TextBlock
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Right,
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
            Margin = new Thickness(0),
            Padding = new Thickness(0),
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1),
            Background = OverlaySwatchBrush(color),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Style = ListRowFormat.PlainButton,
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
            Width = 16,
            Height = 16,
            MinWidth = 0,
            MinHeight = 0,
            Margin = new Thickness(0),
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            BorderBrush = Brushes.Transparent,
            Background = Brushes.Transparent,
            Style = ListRowFormat.IconToggle,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsChecked = visible,
            Tag = node
        };
        toggle.Checked += (_, _) => ListRowFormat.ApplyVisibleFace(toggle);
        toggle.Unchecked += (_, _) => ListRowFormat.ApplyVisibleFace(toggle);
        ListRowFormat.ApplyVisibleFace(toggle);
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

        FitSlotButton(slot, row);
        slot.Tag = width;
        return true;
    }

    private static void FitSlotButton(Canvas slot, Border row)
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
