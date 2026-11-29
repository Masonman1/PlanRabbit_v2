using System.Windows;
using System.Windows.Input;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _pastePageWatch;

    private bool _pastePageApplying;

    private string _pasteOpenPage = "";

    private string? _pasteShownPage;

    public void GeometryPastePage(string pageId)
    {
        pageId ??= "";
        var changed = !string.Equals(_pasteOpenPage, pageId, StringComparison.Ordinal);
        _pasteOpenPage = pageId;
        if (_paste is not { Armed: true })
            return;

        if (changed && IsMouseOver)
        {
            var page = ViewToPage(Mouse.GetPosition(this));
            if (double.IsFinite(page.X) && double.IsFinite(page.Y))
                _pastePointer = page;
        }

        ShowPasteGhost();
    }

    public void EnsurePastePageWatch(Window window)
    {
        if (_pastePageWatch || window is null)
            return;

        _pastePageWatch = true;
        LayoutUpdated += OnPastePageLayout;
        GeometryPastePage(PasteTargetPage());
    }

    public void PasteShownPage(string pageId)
    {
        _pasteShownPage = pageId ?? "";
    }

    public string PasteTargetPage()
    {
        if (_pasteShownPage is not null)
            return _pasteShownPage;

        var pageId = PageIdOfThisSheet();
        if (string.IsNullOrEmpty(pageId))
            pageId = LastPage.ShownPage(MainShownTabPageId());

        if (string.IsNullOrEmpty(pageId))
            pageId = ScalePageId();

        return pageId ?? "";
    }

    private void OnPastePageLayout(object? sender, EventArgs e)
    {
        if (_pastePageApplying || _paste is not { Armed: true })
            return;

        var pageId = PasteTargetPage();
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
