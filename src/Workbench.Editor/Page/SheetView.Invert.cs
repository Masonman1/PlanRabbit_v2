using System.Windows.Media;
using System.Windows.Media.Imaging;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    private BitmapSource? _invertFrom;

    private BitmapSource? _invertOf;

    public void ApplyPageInvert()
    {
        if (SheetCanvas is null)
            return;

        var on = new AppPreference().ReadInvert();
        ShowInvertCanvas(on);
        if (_pageImage is null)
            return;

        if (!on)
        {
            if (_shown is not null && !ReferenceEquals(_pageImage.Source, _shown))
                _pageImage.Source = _shown;

            _invertFrom = null;
            _invertOf = null;
            return;
        }

        if (_shown is null)
        {
            _invertFrom = null;
            _invertOf = null;
            return;
        }

        if (ReferenceEquals(_invertFrom, _shown) && _invertOf is not null && ReferenceEquals(_pageImage.Source, _invertOf))
            return;

        var flipped = InvertPage.Flip(_shown);
        _invertFrom = _shown;
        _invertOf = flipped;
        _pageImage.Source = flipped;
    }

    private void ShowInvertCanvas(bool on)
    {
        if (SheetCanvas is null)
            return;

        var brush = InvertPage.CanvasBrush(on);
        if (SheetCanvas.Background is SolidColorBrush solid
            && brush is SolidColorBrush next
            && solid.Color == next.Color)
            return;

        SheetCanvas.Background = brush;
    }
}
