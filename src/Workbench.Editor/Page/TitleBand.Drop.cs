using System.Windows;

namespace Workbench.Editor;

public partial class SheetView
{
    public void DropPageFiles()
    {
        _prefetched.Clear();
        _keep.Clear();
        _shownKept = false;
        _openPlace = null;
        if (_pageImage is not null)
        {
            _pageImage.Source = null;
            _pageImage.Visibility = Visibility.Collapsed;
        }

        _shown = null;
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
