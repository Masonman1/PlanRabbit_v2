using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    private readonly Dictionary<string, double> _feetPerPaperInchByPage = new();

    public void Scale(string currentPageId, double feetPerPaperInch)
    {
        var missing = new PageStore().ScaleFor(
            _folder,
            currentPageId,
            feetPerPaperInch,
            ScaleCaption(currentPageId));
        if (missing is not null)
        {
            MessageBox.Show(HostWindow(), missing, "Scale", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _feetPerPaperInchByPage[currentPageId] = feetPerPaperInch;
        if (Application.Current?.MainWindow is MainWindow host)
            host.ShowPageVisible(currentPageId);
    }

    public double FeetPerPaperInch(string pageId)
    {
        ApplyStoredScale(pageId);
        if (_feetPerPaperInchByPage.TryGetValue(pageId, out var rate))
            return rate;

        return 0;
    }

    private void ApplyStoredScale(string pageId)
    {
        if (string.IsNullOrEmpty(pageId))
            return;

        if (!new PageStore().TryScaleFor(_folder, pageId, out var rate, out var caption))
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
}
