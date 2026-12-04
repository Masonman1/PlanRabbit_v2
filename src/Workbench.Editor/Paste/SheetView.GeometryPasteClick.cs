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
        sheet.GeometryPasteClick(e, sheet._pastePageId);
    }

    private void GeometryPasteClick(MouseButtonEventArgs e, string pageId)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left || e.ClickCount != 1)
            return;

        if (_paste is not { Armed: true } || _calibrating || _overlayScaling)
            return;

        var view = e.GetPosition(this);
        if (OnLegendOverlay(view))
            return;

        var page = ToPage(view);
        if (!double.IsFinite(page.X) || !double.IsFinite(page.Y))
            return;

        pageId ??= "";
        GeometryPastePage(pageId);
        if (!GeometryPasteScale(pageId))
        {
            e.Handled = true;
            return;
        }

        var keep = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
        if (keep)
            _pasteCtrlChord = true;

        var wrote = GeometryPasteKey(page, pageId);
        if (!keep && wrote && _paste is { Armed: true })
        {
            _paste.Drop();
            ShowPasteGhost();
        }

        e.Handled = true;
    }

    private bool GeometryPasteScale(string pageId)
    {
        if (_paste is not { Armed: true } || string.IsNullOrEmpty(pageId))
            return false;

        ApplyStoredScale(pageId);
        var target = FeetPerPaperInch(pageId);
        if (!double.IsFinite(target) || target <= 0)
            return false;

        var saw = false;
        foreach (var section in _paste.Sections)
        {
            var sourceId = section.PageId ?? "";
            if (string.IsNullOrEmpty(sourceId))
                return false;

            saw = true;
            ApplyStoredScale(sourceId);
            var source = FeetPerPaperInch(sourceId);
            if (!double.IsFinite(source) || source != target)
                return false;
        }

        return saw;
    }
}
