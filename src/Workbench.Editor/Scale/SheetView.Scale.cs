namespace Workbench.Editor;

public partial class SheetView
{
    private readonly Dictionary<string, double> _feetPerPaperInchByPage = new();

    public void Scale(string currentPageId, double feetPerPaperInch)
    {
        _feetPerPaperInchByPage[currentPageId] = feetPerPaperInch;
    }

    public double FeetPerPaperInch(string pageId)
    {
        if (_feetPerPaperInchByPage.TryGetValue(pageId, out var rate))
            return rate;

        return 0;
    }
}
