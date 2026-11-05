using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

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
        if (slot.Children.Count != 1 || slot.Children[0] is not Button scale)
            return;

        var width = Math.Max(0, slot.Width - NodeSlotPad * 2);
        var height = Math.Max(0, row.ActualHeight - NodeSlotPad * 2);
        scale.Width = width;
        scale.Height = height;
        Canvas.SetLeft(scale, NodeSlotPad);
        Canvas.SetTop(scale, NodeSlotPad);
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
