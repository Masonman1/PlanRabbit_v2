using System.Windows;
using System.Windows.Input;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _pastePageWatch;

    private bool _pastePageApplying;

    private string _pasteOpenPage = "";

    private string _pastePageId = "";

    public void GeometryPastePage(string pageId)
    {
        pageId ??= "";
        var changed = !string.Equals(_pasteOpenPage, pageId, StringComparison.Ordinal);
        _pasteOpenPage = pageId;
        if (_paste is not { Armed: true })
            return;

        if (changed && IsMouseOver)
        {
            var page = ToPage(Mouse.GetPosition(this));
            if (double.IsFinite(page.X) && double.IsFinite(page.Y))
                _pastePointer = page;
        }

        ShowPasteGhost();
    }

    public void EnsurePastePageWatch(Window window, string pageId)
    {
        pageId ??= "";
        _pastePageId = pageId;
        if (window is null)
            return;

        if (!_pastePageWatch)
        {
            _pastePageWatch = true;
            LayoutUpdated += OnPastePageLayout;
        }

        GeometryPastePage(pageId);
    }

    private void OnPastePageLayout(object? sender, EventArgs e)
    {
        if (_pastePageApplying || _paste is not { Armed: true })
            return;

        var pageId = _pastePageId;
        if (string.IsNullOrEmpty(pageId) || string.Equals(pageId, _pasteOpenPage, StringComparison.Ordinal))
            return;

        _pastePageApplying = true;
        try
        {
            GeometryPastePage(pageId);
        }
        finally
        {
            _pastePageApplying = false;
        }
    }
}
