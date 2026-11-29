using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class SlotTreeView
{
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

    private void WatchRow(Border row)
    {
        if (!TrackRow(row))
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
            ReleaseRow(row);
        };
        row.Unloaded += unload;
        row.LayoutUpdated += align;
        Pin(row);
        if (AlignRow(row))
            row.LayoutUpdated -= align;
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

    internal static T? Ancestor<T>(DependencyObject start) where T : DependencyObject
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
