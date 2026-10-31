using System.Windows;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _pastePageWatch;

    private string _pasteOpenPage = "";

    public void GeometryPastePage(string pageId)
    {
        pageId ??= "";
        var changed = !string.Equals(_pasteOpenPage, pageId, StringComparison.Ordinal);
        _pasteOpenPage = pageId;
        if (!changed || _paste is not { Armed: true })
            return;

        ShowPasteGhost();
    }

    public void EnsurePastePageWatch(Window window)
    {
        if (_pastePageWatch || window is null)
            return;

        _pastePageWatch = true;
        window.Activated += OnPastePageActivated;
        GeometryPastePage(PasteTargetPage());
    }

    public string PasteTargetPage()
    {
        var pageId = LastPage.ShownPageId;
        if (string.IsNullOrEmpty(pageId))
            pageId = ScalePageId();

        return pageId ?? "";
    }

    private void OnPastePageActivated(object? sender, EventArgs e)
    {
        GeometryPastePage(PasteTargetPage());
    }
}
