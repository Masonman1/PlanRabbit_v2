using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Workbench.Editor;

public static class ToolRow
{
    private static readonly DependencyProperty WiredProperty = DependencyProperty.RegisterAttached(
        "Wired",
        typeof(bool),
        typeof(ToolRow),
        new PropertyMetadata(false));

    public static Image? Apply(Border row, Action? onStart, Action? onProperties)
    {
        var mark = PlaceMark(row, onStart);
        PlaceMenu(row, onProperties);
        return mark;
    }

    private static Image? PlaceMark(Border row, Action? onStart)
    {
        var slot = SlotTreeView.NamedChild<Canvas>(row, "NodeSlot");
        if (slot is null)
            return null;

        var mark = WiredMark(slot);
        if (onStart is null)
        {
            if (mark is not null)
                slot.Children.Remove(mark);

            return null;
        }

        if (mark is null)
        {
            if (slot.Children.Count > 0)
                return null;

            mark = ListRowFormat.Icon("OnOffGreen16.png");
            mark.IsHitTestVisible = true;
            mark.HorizontalAlignment = HorizontalAlignment.Left;
            mark.Visibility = Visibility.Collapsed;
            SlotTreeView.SetShowOnHover(mark, true);
            mark.SetValue(WiredProperty, true);
            mark.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnStart), true);
            slot.Children.Add(mark);
        }

        mark.Tag = onStart;
        return mark;
    }

    private static void PlaceMenu(Border row, Action? onProperties)
    {
        var item = HostItem(row);
        if (item is null)
            return;

        if (onProperties is null)
        {
            if (item.ContextMenu is ContextMenu existing && Wired(existing))
                item.ContextMenu = null;

            return;
        }

        if (item.ContextMenu is ContextMenu menu && Wired(menu) && menu.Items.Count == 1 && menu.Items[0] is MenuItem held)
        {
            held.Tag = onProperties;
            return;
        }

        var properties = new MenuItem { Header = "Properties", Tag = onProperties };
        properties.Click += OnProperties;
        var created = new ContextMenu
        {
            PlacementTarget = item,
            Placement = PlacementMode.MousePoint
        };
        created.SetValue(WiredProperty, true);
        created.Items.Add(properties);
        item.ContextMenu = created;
    }

    private static Image? WiredMark(Canvas slot)
    {
        foreach (UIElement child in slot.Children)
        {
            if (child is Image image && Wired(image))
                return image;
        }

        return null;
    }

    private static TreeViewItem? HostItem(DependencyObject start)
    {
        var current = start;
        while (current is not null)
        {
            if (current is TreeViewItem item)
                return item;

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private static bool Wired(DependencyObject element)
    {
        return element.GetValue(WiredProperty) is true;
    }

    private static void OnStart(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        if (sender is not Image mark || mark.Tag is not Action onStart)
            return;

        e.Handled = true;
        onStart();
    }

    private static void OnProperties(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && item.Tag is Action onProperties)
            onProperties();
    }
}
