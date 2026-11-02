using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Workbench.Data;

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

    public TransformGroup ToTransform(int rotation, double levelDegrees, double pixelWidth, double pixelHeight)
    {
        var group = new TransformGroup();
        group.Children.Add(new ScaleTransform(Scale, Scale));
        group.Children.Add(new TranslateTransform(OffsetX, OffsetY));
        if (pixelWidth <= 0 || pixelHeight <= 0 || Scale <= 0)
            return group;

        var quarter = rotation != 0;
        var level = levelDegrees != 0 && double.IsFinite(levelDegrees);
        if (!quarter && !level)
            return group;

        var centerX = OffsetX + (pixelWidth * Scale / 2);
        var centerY = OffsetY + (pixelHeight * Scale / 2);
        if (quarter)
            group.Children.Add(new RotateTransform(rotation, centerX, centerY));

        if (level)
            group.Children.Add(new RotateTransform(levelDegrees, centerX, centerY));

        return group;
    }
}

public partial class SheetView
{
    private PageViewTransform _view;

    private int _rotation;

    private double _levelDegrees;

    private string _rotationPageId = "";

    private PageStroke? _pageStroke;

    private bool _pageStrokeHooked;

    public PageViewTransform ViewTransform => _view;

    public void ShowPageRotation(int rotation)
    {
        _rotation = Quarter(rotation);
        var pageId = PageIdOfThisSheet();
        if (pageId.Length > 0)
            _rotationPageId = pageId;

        FitRaster();
    }

    public void ShowPageLevel(double levelDegrees)
    {
        _levelDegrees = double.IsFinite(levelDegrees) ? levelDegrees : 0;
        var pageId = PageIdOfThisSheet();
        if (pageId.Length > 0)
            _rotationPageId = pageId;

        FitRaster();
    }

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
            if (_pageStroke is not null)
                _pageStroke.Visibility = Visibility.Collapsed;

            ApplyPageInvert();
            return;
        }

        _shown = source;
        _pageImage.Visibility = Visibility.Visible;
        _frameWidth = source.PixelWidth;
        _frameHeight = source.PixelHeight;
        _pageImage.Width = _frameWidth;
        _pageImage.Height = _frameHeight;
        ReadStoredView();
        if (_view.Scale > 0)
            ApplyPageTransform();

        ApplyPageInvert();
    }

    public void FitRaster()
    {
        if (_framingBand || _shown is null)
            return;

        ReadStoredView();
        var pixelsWide = _shown.PixelWidth;
        var pixelsHigh = _shown.PixelHeight;
        if (_levelDegrees != 0)
        {
            FitLevel(pixelsWide, pixelsHigh);
            return;
        }

        var turned = _rotation is 90 or 270;
        var boxWide = turned ? pixelsHigh : pixelsWide;
        var boxHigh = turned ? pixelsWide : pixelsHigh;
        if (!PageFitPan.TryFit(ActualWidth, ActualHeight, boxWide, boxHigh, out var transform))
        {
            _fitWhenSized = true;
            return;
        }

        _fitWhenSized = false;
        if (turned)
        {
            transform = new PageViewTransform(
                transform.Scale,
                (ActualWidth - (pixelsWide * transform.Scale)) / 2,
                (ActualHeight - (pixelsHigh * transform.Scale)) / 2);
        }

        _view = transform;
        ApplyPageTransform();
    }

    private void FitLevel(int pixelsWide, int pixelsHigh)
    {
        var radians = (_rotation + _levelDegrees) * Math.PI / 180.0;
        var cos = Math.Abs(Math.Cos(radians));
        var sin = Math.Abs(Math.Sin(radians));
        var boxWide = (pixelsWide * cos) + (pixelsHigh * sin);
        var boxHigh = (pixelsWide * sin) + (pixelsHigh * cos);
        if (ActualWidth <= 0 || ActualHeight <= 0 || boxWide <= 0 || boxHigh <= 0
            || !double.IsFinite(boxWide) || !double.IsFinite(boxHigh))
        {
            _fitWhenSized = true;
            return;
        }

        var scale = Math.Min(ActualWidth / boxWide, ActualHeight / boxHigh);
        if (!double.IsFinite(scale) || scale <= 0)
        {
            _fitWhenSized = true;
            return;
        }

        _fitWhenSized = false;
        _view = new PageViewTransform(
            scale,
            (ActualWidth - (pixelsWide * scale)) / 2,
            (ActualHeight - (pixelsHigh * scale)) / 2);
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
        {
            if (_pageStroke is not null)
                _pageStroke.Visibility = Visibility.Collapsed;

            return;
        }

        _pageImage.RenderTransform = _view.ToTransform(_rotation, _levelDegrees, _frameWidth, _frameHeight);
        ShowPageStroke();
        if (_calibrateLine is not null)
            _calibrateLine.RenderTransform = _pageImage.RenderTransform;

        StickLevelLine();
        ShowPasteGhost();
    }

    private void ReadStoredView()
    {
        var pageId = PageIdOfThisSheet();
        if (pageId.Length == 0 || pageId == _rotationPageId)
            return;

        if (_leveling && _levelPageId.Length > 0 && _levelPageId != pageId)
            CancelLevel();

        _rotationPageId = pageId;
        try
        {
            _rotation = new PageStore().RotationOf(pageId);
        }
        catch (Exception)
        {
            _rotation = 0;
        }

        try
        {
            _levelDegrees = new PageStore().LevelOf(pageId);
        }
        catch (Exception)
        {
            _levelDegrees = 0;
        }
    }

    private string PageIdOfThisSheet()
    {
        var main = HostWindow();
        if (main is null)
            return "";

        return main.PageIdOfSheet(this);
    }

    private MainWindow? HostWindow()
    {
        DependencyObject? node = this;
        while (node is not null)
        {
            if (node is MainWindow main)
                return main;

            DependencyObject? next = null;
            if (node is Visual)
                next = VisualTreeHelper.GetParent(node);

            if (next is null)
                next = LogicalTreeHelper.GetParent(node);

            node = next;
        }

        var application = Application.Current;
        if (application is null)
            return null;

        if (application.MainWindow is MainWindow current)
            return current;

        foreach (Window open in application.Windows)
        {
            if (open is MainWindow found)
                return found;
        }

        return null;
    }

    private void ShowPageStroke()
    {
        if (SheetCanvas is null || _pageImage is null)
            return;

        if (_pageStroke is null)
        {
            _pageStroke = new PageStroke(this);
            Canvas.SetLeft(_pageStroke, 0);
            Canvas.SetTop(_pageStroke, 0);
            Panel.SetZIndex(_pageStroke, 1);
            SheetCanvas.Children.Add(_pageStroke);
        }

        if (!_pageStrokeHooked)
        {
            _pageStrokeHooked = true;
            AddHandler(PreviewMouseMoveEvent, new MouseEventHandler((_, _) => _pageStroke?.InvalidateVisual()), true);
            AddHandler(PreviewMouseDownEvent, new MouseButtonEventHandler((_, _) => _pageStroke?.InvalidateVisual()), true);
            AddHandler(PreviewMouseUpEvent, new MouseButtonEventHandler((_, _) => _pageStroke?.InvalidateVisual()), true);
        }

        _pageStroke.Width = _frameWidth;
        _pageStroke.Height = _frameHeight;
        _pageStroke.RenderTransform = _pageImage.RenderTransform;
        _pageStroke.Visibility = Visibility.Visible;
        _pageStroke.InvalidateVisual();
    }

    private static int Quarter(int degrees)
    {
        var rotation = degrees % 360;
        if (rotation < 0)
            rotation += 360;

        if (rotation == 90 || rotation == 180 || rotation == 270)
            return rotation;

        return 0;
    }

    private sealed class PageStroke : FrameworkElement
    {
        private readonly SheetView _sheet;

        public PageStroke(SheetView sheet)
        {
            _sheet = sheet;
            IsHitTestVisible = false;
            SnapsToDevicePixels = true;
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            _sheet.PaintSections(drawingContext);
            _sheet.PaintVertices(drawingContext);
            _sheet.PaintDraft(drawingContext);
        }
    }
}
