using System.Windows;

namespace Workbench.Editor;

public partial class MainWindow
{
    private GridLength _pagePaneWidth = new(208);

    private bool _pagePaneOpen = true;

    private enum LeftPaneView
    {
        Pages,
        TakeoffSummary,
    }

    private void PagePaneCollapseClick(object sender, RoutedEventArgs e)
    {
        if (_pagePaneOpen)
        {
            _pagePaneWidth = PagePaneColumn.Width;
            PagePane.Visibility = Visibility.Collapsed;
            PagePaneSplitter.Visibility = Visibility.Collapsed;
            PagePaneColumn.Width = GridLength.Auto;
            _pagePaneOpen = false;
            return;
        }

        PagePaneColumn.Width = _pagePaneWidth;
        PagePane.Visibility = Visibility.Visible;
        PagePaneSplitter.Visibility = Visibility.Visible;
        _pagePaneOpen = true;
    }

    private void PagesPaneClick(object sender, RoutedEventArgs e)
    {
        ShowLeftPane(LeftPaneView.Pages);
    }

    private void TakeoffSummaryPaneClick(object sender, RoutedEventArgs e)
    {
        ShowLeftPane(LeftPaneView.TakeoffSummary);
    }

    private void ShowLeftPane(LeftPaneView view)
    {
        PageTreePane.Visibility = view == LeftPaneView.Pages ? Visibility.Visible : Visibility.Collapsed;
        PageItems.Visibility = view == LeftPaneView.TakeoffSummary ? Visibility.Visible : Visibility.Collapsed;
    }
}
