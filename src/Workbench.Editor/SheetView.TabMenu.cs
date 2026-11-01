using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace Workbench.Editor;

public partial class SheetView
{
    private static readonly int TabMenuHook = HookTabMenu();

    private bool _tabMenuArmed;

    private static int HookTabMenu()
    {
        EventManager.RegisterClassHandler(
            typeof(ContextMenu),
            ContextMenu.OpenedEvent,
            new RoutedEventHandler(OnTabMenuOpened));
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnTabMenuLoaded));
        return 0;
    }

    private static void OnTabMenuLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not SheetView sheet || sheet._tabMenuArmed)
            return;

        _ = TabMenuHook;
        sheet._tabMenuArmed = true;
        sheet.Dispatcher.BeginInvoke(new Action(sheet.ArmTabMenuClick), DispatcherPriority.ApplicationIdle);
    }

    private void ArmTabMenuClick()
    {
        AddHandler(
            PreviewMouseRightButtonUpEvent,
            new MouseButtonEventHandler(OnSheetTabMenuClick),
            handledEventsToo: false);
    }

    private void OnSheetTabMenuClick(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Right)
            return;

        var menu = new ContextMenu
        {
            PlacementTarget = this,
            Placement = PlacementMode.MousePoint
        };
        menu.Items.Add(NewEmptyTabItem());
        menu.IsOpen = true;
        e.Handled = true;
    }

    private static void OnTabMenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu || menu.PlacementTarget is not SheetView)
            return;

        foreach (var item in menu.Items)
        {
            if (item is MenuItem existing && existing.Header is "New empty tab")
                return;
        }

        menu.Items.Add(NewEmptyTabItem());
    }

    private static MenuItem NewEmptyTabItem()
    {
        var item = new MenuItem { Header = "New empty tab" };
        item.Click += (_, _) =>
        {
            var menu = ItemsControl.ItemsControlFromItemContainer(item) as ContextMenu
                ?? item.Parent as ContextMenu;
            if (menu is not null && Window.GetWindow(menu.PlacementTarget) is MainWindow window)
                window.NewEmptyTab();
        };
        return item;
    }
}
