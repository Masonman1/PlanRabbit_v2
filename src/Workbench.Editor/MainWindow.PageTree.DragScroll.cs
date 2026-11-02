using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Workbench.Editor;

public partial class MainWindow
{
    private int _pageTreeScrollTick;

    private DispatcherTimer? _pageTreeScrollTimer;

    private bool ScrollNearEdge(Point point)
    {
        if (point.Y < 0 || point.Y > PageTree.ActualHeight || PageTree.ActualHeight <= 0)
            return false;

        var viewer = PageTreeScroll();
        if (viewer is null || viewer.ScrollableHeight <= 0)
            return false;

        var band = 24.0;
        if (PageTree.ActualHeight < 48)
            band = PageTree.ActualHeight / 4;

        if (band < 4)
            return false;

        var now = Environment.TickCount;
        if (unchecked(now - _pageTreeScrollTick) < 40)
            return false;

        if (point.Y < band)
        {
            if (viewer.VerticalOffset <= 0)
                return false;

            _pageTreeScrollTick = now;
            viewer.LineUp();
            PageTree.UpdateLayout();
            return true;
        }

        if (point.Y > PageTree.ActualHeight - band)
        {
            if (viewer.VerticalOffset >= viewer.ScrollableHeight)
                return false;

            _pageTreeScrollTick = now;
            viewer.LineDown();
            PageTree.UpdateLayout();
            return true;
        }

        return false;
    }

    private void StartDragScroll()
    {
        if (_pageTreeScrollTimer is null)
        {
            _pageTreeScrollTimer = new DispatcherTimer(DispatcherPriority.Input)
            {
                Interval = TimeSpan.FromMilliseconds(50)
            };
            _pageTreeScrollTimer.Tick += PageTreeScrollTick;
        }

        _pageTreeScrollTimer.Start();
    }

    private void StopDragScroll()
    {
        _pageTreeScrollTimer?.Stop();
    }

    private void PageTreeScrollTick(object? sender, EventArgs e)
    {
        KeepDragInView();
    }

    private void KeepDragInView()
    {
        var drag = _pageTreeDrag;
        if (drag is null || !_pageTreeDragInside)
            return;

        if (!ScrollNearEdge(_pageTreeDragPoint))
            return;

        var drop = DropAt(_pageTreeDragPoint);
        if (CanDrop(drag, drop))
            ShowDragMark(drop);
        else
            ClearDragMark();
    }

    private ScrollViewer? PageTreeScroll()
    {
        return FindScroll(PageTree);
    }

    private static ScrollViewer? FindScroll(DependencyObject parent)
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is ScrollViewer viewer)
                return viewer;

            var nested = FindScroll(child);
            if (nested is not null)
                return nested;
        }

        return null;
    }
}
