using System.Windows;

namespace Workbench.Editor;

public partial class SheetView
{
    static SheetView()
    {
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnSelectLoaded));
    }

    private static void OnSelectLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not SheetView view)
            return;

        view.ArmSectionMove();
        view.ArmPointEdit();
        view.ArmPointInsert();
        view.ArmVertexContext();
        view.ArmEdgeContext();
        view.ArmDeleteKey();
    }
}
