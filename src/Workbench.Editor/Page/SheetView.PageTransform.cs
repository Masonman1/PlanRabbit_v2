using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Workbench.Editor;

public readonly record struct PageViewTransform(double Scale, double OffsetX, double OffsetY)
{
    public const double WheelStep = 1.1;

    public PageViewTransform Pan(double dx, double dy)
    {
        return new PageViewTransform(Scale, OffsetX + dx, OffsetY + dy);
    }

    public PageViewTransform ZoomAt(double viewX, double viewY, double factor)
    {
        if (Scale <= 0 || !double.IsFinite(Scale) || !double.IsFinite(factor) || factor <= 0)
            return this;

        var next = Scale * factor;
        if (!double.IsFinite(next) || next <= 0)
            return this;

        var pageX = (viewX - OffsetX) / Scale;
        var pageY = (viewY - OffsetY) / Scale;
        var offsetX = viewX - pageX * next;
        var offsetY = viewY - pageY * next;
        if (!double.IsFinite(offsetX) || !double.IsFinite(offsetY))
            return this;

        return new PageViewTransform(next, offsetX, offsetY);
    }

    public static double WheelFactor(int delta)
    {
        if (delta == 0)
            return 1;

        return Math.Pow(WheelStep, delta / 120.0);
    }

    public TransformGroup ToTransform()
    {
        var group = new TransformGroup();
        group.Children.Add(new ScaleTransform(Scale, Scale));
        group.Children.Add(new TranslateTransform(OffsetX, OffsetY));
        return group;
    }
}

public partial class SheetView
{
    private PageViewTransform _view;

    public PageViewTransform ViewTransform => _view;

    public void ShowPageBitmap(BitmapSource? source)
    {
        if (SheetCanvas is null)
            return;

        if (_pageImage is null)
        {
            _pageImage = new Image
            {
                Stretch = Stretch.Fill,
                IsHitTestVisible = false,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
            Canvas.SetLeft(_pageImage, 0);
            Canvas.SetTop(_pageImage, 0);
            SheetCanvas.Children.Add(_pageImage);
        }

        _pageImage.Source = source;
        if (source is null)
        {
            _shown = null;
            _pageImage.Visibility = Visibility.Collapsed;
            return;
        }

        _shown = source;
        _pageImage.Visibility = Visibility.Visible;
        _frameWidth = source.PixelWidth;
        _frameHeight = source.PixelHeight;
        _pageImage.Width = _frameWidth;
        _pageImage.Height = _frameHeight;
    }

    public void FitRaster()
    {
        if (_framingBand || _shown is null)
            return;

        if (!PageFitPan.TryFit(ActualWidth, ActualHeight, _shown.PixelWidth, _shown.PixelHeight, out var transform))
        {
            _fitWhenSized = true;
            return;
        }

        _fitWhenSized = false;
        _view = transform;
        ApplyPageTransform();
    }

    public void PanBy(double dx, double dy)
    {
        if (_framingBand || _shown is null || !double.IsFinite(dx) || !double.IsFinite(dy))
            return;

        AdoptRenderedTransform();
        if (_view.Scale <= 0)
            return;

        _view = _view.Pan(dx, dy);
        ApplyPageTransform();
    }

    public void WheelZoom(double viewX, double viewY, int delta)
    {
        // The wheel scales pixels already shown. It does not decode.
        if (_framingBand || _shown is null || delta == 0)
            return;

        AdoptRenderedTransform();
        if (_view.Scale <= 0)
            return;

        _view = _view.ZoomAt(viewX, viewY, PageViewTransform.WheelFactor(delta));
        ApplyPageTransform();
    }

    private void AdoptRenderedTransform()
    {
        if (_pageImage?.RenderTransform is not TransformGroup group || group.Children.Count < 2)
            return;

        if (group.Children[0] is not ScaleTransform scale || group.Children[1] is not TranslateTransform move)
            return;

        if (scale.ScaleX <= 0 || !double.IsFinite(scale.ScaleX))
            return;

        _view = new PageViewTransform(scale.ScaleX, move.X, move.Y);
    }

    private void ApplyPageTransform()
    {
        var viewWidth = ActualWidth;
        var viewHeight = ActualHeight;
        if (viewWidth > 0 && viewHeight > 0)
            SheetCanvas.Clip = new RectangleGeometry(new Rect(0, 0, viewWidth, viewHeight));

        if (_pageImage is null || _shown is null || _framingBand || _view.Scale <= 0)
            return;

        _pageImage.RenderTransform = _view.ToTransform();
    }
}
