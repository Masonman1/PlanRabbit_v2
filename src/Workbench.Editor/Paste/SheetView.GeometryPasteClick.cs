using System.Windows;
using System.Windows.Input;

namespace Workbench.Editor;

public partial class SheetView
{
    private static readonly int PasteClickHook = HookPasteClick();

    private static int HookPasteClick()
    {
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            UIElement.PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler(OnPasteClick));
        return 0;
    }

    private static void OnPasteClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not SheetView sheet)
            return;

        _ = PasteClickHook;
        sheet.GeometryPasteClick(e);
    }

    private void GeometryPasteClick(MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left || e.ClickCount != 1)
            return;

        if (_paste is not { Armed: true } || _calibrating || _overlayScaling)
            return;

        var view = e.GetPosition(this);
        if (OnLegendOverlay(view))
            return;

        var page = ViewToPage(view);
        if (!double.IsFinite(page.X) || !double.IsFinite(page.Y))
            return;

        GeometryPastePage(PasteTargetPage());
        var keep = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
        if (keep)
            _pasteCtrlChord = true;

        GeometryPasteKey(page);
        if (!keep && _paste is { Armed: true })
        {
            _paste.Drop();
            ShowPasteGhost();
        }

        e.Handled = true;
    }
}
