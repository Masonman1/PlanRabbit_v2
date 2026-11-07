using System.Windows;
using System.Windows.Input;

namespace Workbench.Editor;

public partial class SheetView
{
    private static readonly int SelectControlHook = HookSelectControl();

    private bool _selectControlHooked;

    private static int HookSelectControl()
    {
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnSelectControlLoaded));
        return 0;
    }

    private static void OnSelectControlLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not SheetView sheet || sheet._selectControlHooked)
            return;

        _ = SelectControlHook;
        sheet._selectControlHooked = true;
        sheet.PreviewMouseLeftButtonDown += sheet.OnSelectControlClick;
    }

    private void OnSelectControlClick(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left || e.ClickCount != 1)
            return;

        if (Keyboard.Modifiers != ModifierKeys.Control)
            return;

        var view = e.GetPosition(this);
        if (_calibrating || OnLegendOverlay(view) || ArmedToolId.Length > 0)
            return;

        var page = ViewToPage(view);
        GeometrySelectControlClick(page.X, page.Y);
        _pageStroke?.InvalidateVisual();
    }

    public void GeometrySelectControlClick(double x, double y)
    {
        if (ArmedToolId.Length > 0)
            return;

        if (!TryNearestSection(x, y, out var nearest) || nearest is null || Selection.Contains(nearest))
            return;

        Selection.Add(nearest);
    }
}
