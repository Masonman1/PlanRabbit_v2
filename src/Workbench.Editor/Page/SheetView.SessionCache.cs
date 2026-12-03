using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    private double _lineWidth = 1;

    private void RefreshLineWidth()
    {
        _lineWidth = new AppPreference().ReadLineWidth();
    }

    private double SessionPageScale(string pageId)
    {
        if (string.IsNullOrEmpty(pageId))
            return 0;

        if (_feetPerPaperInchByPage.TryGetValue(pageId, out var rate)
            && double.IsFinite(rate)
            && rate > 0)
            return rate;

        return 0;
    }
}
