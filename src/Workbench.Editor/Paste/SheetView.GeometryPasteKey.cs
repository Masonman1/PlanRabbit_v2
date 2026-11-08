using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        Sheet?.DispatchPasteKeyDown(e);
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        Sheet?.DispatchPasteKeyUp(e);
    }
}

public partial class SheetView
{
    public void DispatchPasteKeyDown(KeyEventArgs e)
    {
        EnsurePasteTracking();
        if (Window.GetWindow(this) is Window window)
            EnsurePastePageWatch(window);

        OnPasteCornerDown(this, e);
        OnPasteCopyKey(this, e);
        OnPasteKeyDown(this, e);
        OnPasteCancelKey(this, e);
    }

    public void DispatchPasteKeyUp(KeyEventArgs e)
    {
        OnPasteCornerUp(this, e);
    }

    public void GeometryPasteKey(GeometryPoint pointer)
    {
        if (_paste is not { Armed: true })
            return;

        if (!double.IsFinite(pointer.X) || !double.IsFinite(pointer.Y))
            return;

        _pastePointer = pointer;
        var pageId = PasteTargetPage();
        if (!string.Equals(pageId, _pasteOpenPage, StringComparison.Ordinal))
            GeometryPastePage(pageId);

        if (_paste.SameInstance)
            GeometryPasteSame(pointer);
        else
            GeometryPasteNew(pointer);

        _pageStroke?.InvalidateVisual();
        if (Application.Current?.MainWindow is MainWindow host)
            host.RefreshInstanceLists();

        ShowPasteGhost();
    }

    private void OnPasteKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.IsRepeat || e.Key != Key.V)
            return;

        if (Keyboard.Modifiers != ModifierKeys.Control)
            return;

        if (Keyboard.FocusedElement is TextBoxBase)
            return;

        if (_paste is not { Armed: true })
            return;

        _pasteCtrlChord = true;
        var pointer = _pastePointer ?? ViewToPage(Mouse.GetPosition(this));
        GeometryPasteKey(pointer);
        e.Handled = true;
    }
}
