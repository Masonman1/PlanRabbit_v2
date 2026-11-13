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

        var slot = SlotTreeView.NamedChild<Canvas>(host, "NodeSlot");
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
        SlotTreeView.FitSlot(slot, row);
        node.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(PageTreeNode.IsSelected))
                ShowOverlayScale(scale, node);
        };
        row.PreviewMouseLeftButtonDown += OnOverlayRowDown;

        AddChildTotal(shared, "");
        overlay.Swatch = AddChildSwatch(shared, node, overlay.Color, OverlayColorClick);
        overlay.VisibleToggle = AddChildVisible(shared, node, overlay.Visible, OverlayVisibleClick);
    }

    private void FillInstanceColumns(Border row, Grid host, PageTreeNode node)
    {
        if (!_instanceNodes.TryGetValue(node, out var instance))
            return;

        var slot = SlotTreeView.NamedChild<Canvas>(host, "NodeSlot");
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
        SlotTreeView.FitSlot(slot, row);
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

        var label = SlotTreeView.NamedChild<TextBlock>(host, "NodeLabel");
        if (label?.Parent is not Grid nameCell || ReferenceEquals(nameCell, host))
            return null;

        if (SlotTreeView.NamedChild<Canvas>(host, "NodeSlot") is null)
            return null;

        Grid.SetIsSharedSizeScope(PageTree, true);
        host.Children.Remove(nameCell);
        var cluster = SlotTreeView.NamedChild<Grid>(host, "NodeCluster");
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
            Background = ListRowFormat.Swatch(color),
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
