using System.Windows;
using System.Windows.Input;

namespace Workbench.Editor;

public partial class SheetView
{
    private void OnLegendDown(object sender, MouseButtonEventArgs e)
    {
        if (_legend is null || e.ChangedButton != MouseButton.Left)
            return;

        _legendDrag = true;
        _legendDragView = e.GetPosition(this);
        _legendDragPage = _legendPage;
        _legend.CaptureMouse();
        e.Handled = true;
    }

    private void OnLegendMove(object sender, MouseEventArgs e)
    {
        if (!_legendDrag || e.LeftButton != MouseButtonState.Pressed)
            return;

        var view = e.GetPosition(this);
        ReadCalibrateView(out var scale, out _, out _);
        var page = new Rect(
            _legendDragPage.X + ((view.X - _legendDragView.X) / scale),
            _legendDragPage.Y + ((view.Y - _legendDragView.Y) / scale),
            _legendDragPage.Width,
            _legendDragPage.Height);
        PlaceLegend(page);
        e.Handled = true;
    }

    private void OnLegendUp(object sender, MouseButtonEventArgs e)
    {
        if (!_legendDrag || e.ChangedButton != MouseButton.Left)
            return;

        FinishLegendDrag();
        e.Handled = true;
    }

    private void OnLegendLostCapture(object sender, MouseEventArgs e)
    {
        if (!_legendDrag)
            return;

        FinishLegendDrag();
    }

    private void FinishLegendDrag()
    {
        _legendDrag = false;
        if (_legend is not null && _legend.IsMouseCaptured)
            _legend.ReleaseMouseCapture();

        var pageId = ScalePageId();
        if (string.IsNullOrEmpty(pageId) || _legendPage == _legendDragPage)
            return;

        _legendBox[pageId] = _legendPage;
        _legendMark = 0;
    }
}
