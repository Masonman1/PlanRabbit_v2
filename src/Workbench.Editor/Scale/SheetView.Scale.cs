using System.Data.Common;
using System.IO;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    private readonly Dictionary<string, double> _feetPerPaperInchByPage = new();

    public void Scale(string currentPageId, double feetPerPaperInch)
    {
        new PageStore().Scale(currentPageId, feetPerPaperInch, ScaleCaption(currentPageId));
        _feetPerPaperInchByPage[currentPageId] = feetPerPaperInch;
    }

    public double FeetPerPaperInch(string pageId)
    {
        if (_feetPerPaperInchByPage.TryGetValue(pageId, out var rate))
            return rate;

        return 0;
    }

    private void ApplyStoredScale(string pageId)
    {
        if (string.IsNullOrEmpty(pageId))
            return;

        try
        {
            if (!new PageStore().TryScale(pageId, out var rate, out var caption))
            {
                _feetPerPaperInchByPage.Remove(pageId);
                _scaleCaption.Remove(pageId);
                return;
            }

            _feetPerPaperInchByPage[pageId] = rate;
            if (string.IsNullOrEmpty(caption))
                _scaleCaption.Remove(pageId);
            else
                _scaleCaption[pageId] = caption;
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
        }
    }
}
