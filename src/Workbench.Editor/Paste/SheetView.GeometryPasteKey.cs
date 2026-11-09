using System.Windows;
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
        OnPasteCancelKey(this, e);
    }

    public void DispatchPasteKeyUp(KeyEventArgs e)
    {
        OnPasteCornerUp(this, e);
    }

    public bool GeometryPasteKey(GeometryPoint pointer)
    {
        if (_paste is not { Armed: true })
            return false;

        if (!double.IsFinite(pointer.X) || !double.IsFinite(pointer.Y))
            return false;

        _pastePointer = pointer;
        var pageId = PasteTargetPage();
        if (!string.Equals(pageId, _pasteOpenPage, StringComparison.Ordinal))
            GeometryPastePage(pageId);

        var wrote = _paste.SameInstance
            ? GeometryPasteSame(pointer)
            : GeometryPasteNew(pointer);

        _pageStroke?.InvalidateVisual();
        if (Application.Current?.MainWindow is MainWindow host)
            host.RefreshInstanceLists();

        ShowPasteGhost();
        return wrote;
    }
}
