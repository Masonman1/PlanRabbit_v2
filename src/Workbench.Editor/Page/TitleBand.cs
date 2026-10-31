using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Workbench.Editor;

public readonly record struct TitleNeighbor(string PageId, string FullPath);

public static class TitleBand
{
    public const double WidthInches = 6;

    public const double HeightInches = 2;

    public const double Dpi = 200;

    // Bottom-right corner: 6 inches wide and 2 inches high at 200 DPI, clamped to the page.
    public static Rect Rectangle(int pixelWidth, int pixelHeight)
    {
        if (pixelWidth <= 0 || pixelHeight <= 0)
            return Rect.Empty;

        var bandWidth = Math.Round(WidthInches * Dpi, MidpointRounding.AwayFromZero);
        var bandHeight = Math.Round(HeightInches * Dpi, MidpointRounding.AwayFromZero);
        if (bandWidth < 1)
            bandWidth = 1;

        if (bandHeight < 1)
            bandHeight = 1;

        if (bandWidth > pixelWidth)
            bandWidth = pixelWidth;

        if (bandHeight > pixelHeight)
            bandHeight = pixelHeight;

        return new Rect(pixelWidth - bandWidth, pixelHeight - bandHeight, bandWidth, bandHeight);
    }

    public static bool TryPlace(
        double viewWidth,
        double viewHeight,
        int pixelWidth,
        int pixelHeight,
        bool titleBand,
        out double scale,
        out double offsetX,
        out double offsetY)
    {
        scale = 0;
        offsetX = 0;
        offsetY = 0;
        if (viewWidth <= 0 || viewHeight <= 0 || pixelWidth <= 0 || pixelHeight <= 0)
            return false;

        var band = titleBand
            ? Rectangle(pixelWidth, pixelHeight)
            : new Rect(0, 0, pixelWidth, pixelHeight);
        if (band.IsEmpty || band.Width <= 0 || band.Height <= 0)
            return false;

        scale = Math.Min(viewWidth / band.Width, viewHeight / band.Height);
        if (titleBand)
            scale /= 2;

        if (!double.IsFinite(scale) || scale <= 0)
            return false;

        offsetX = (viewWidth - band.Width * scale) / 2 - band.X * scale;
        offsetY = (viewHeight - band.Height * scale) / 2 - band.Y * scale;
        return true;
    }
}

public partial class SheetView
{
    private readonly Dictionary<string, BitmapSource> _prefetched = new();

    private readonly HashSet<string> _keep = new();

    private Image? _pageImage;

    private BitmapSource? _shown;

    private int _frameWidth;

    private int _frameHeight;

    private bool _framingBand;

    private bool _frameHooked;

    public void FrameTitleBand(string pageId, string fullPath, int pixelWidth, int pixelHeight)
    {
        EnsureFrameHook();
        var source = LoadFrame(pageId, fullPath);
        _keep.Clear();
        if (!string.IsNullOrEmpty(pageId))
            _keep.Add(pageId);

        _framingBand = true;
        ShowFrame(source, pixelWidth, pixelHeight);
    }

    public void Prefetch(IReadOnlyList<TitleNeighbor> neighbors)
    {
        if (neighbors is not null)
        {
            foreach (var neighbor in neighbors)
            {
                if (string.IsNullOrEmpty(neighbor.PageId))
                    continue;

                _keep.Add(neighbor.PageId);
                LoadFrame(neighbor.PageId, neighbor.FullPath);
            }
        }

        var stale = new List<string>();
        foreach (var id in _prefetched.Keys)
        {
            if (!_keep.Contains(id))
                stale.Add(id);
        }

        foreach (var id in stale)
            _prefetched.Remove(id);
    }

    public void FitSheet()
    {
        _framingBand = false;
        ApplyFrame();
    }

    private void EnsureFrameHook()
    {
        if (_frameHooked)
            return;

        _frameHooked = true;
        SizeChanged += (_, _) => ApplyFrame();
    }

    private void ShowFrame(BitmapSource? source, int pixelWidth, int pixelHeight)
    {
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
            ApplyFrame();
            return;
        }

        _shown = source;
        _pageImage.Visibility = Visibility.Visible;
        _frameWidth = source.PixelWidth > 0 ? source.PixelWidth : pixelWidth;
        _frameHeight = source.PixelHeight > 0 ? source.PixelHeight : pixelHeight;
        _pageImage.Width = _frameWidth;
        _pageImage.Height = _frameHeight;
        ApplyFrame();
    }

    private void ApplyFrame()
    {
        var viewWidth = ActualWidth;
        var viewHeight = ActualHeight;
        if (viewWidth > 0 && viewHeight > 0)
            SheetCanvas.Clip = new RectangleGeometry(new Rect(0, 0, viewWidth, viewHeight));

        if (_pageImage is null || _shown is null)
            return;

        if (!TitleBand.TryPlace(viewWidth, viewHeight, _frameWidth, _frameHeight, _framingBand, out var scale, out var offsetX, out var offsetY))
            return;

        var group = new TransformGroup();
        group.Children.Add(new ScaleTransform(scale, scale));
        group.Children.Add(new TranslateTransform(offsetX, offsetY));
        _pageImage.RenderTransform = group;
    }

    private BitmapSource? LoadFrame(string pageId, string fullPath)
    {
        if (string.IsNullOrEmpty(pageId))
            return null;

        if (_prefetched.TryGetValue(pageId, out var cached))
            return cached;

        if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
            return null;

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            image.UriSource = new Uri(fullPath, UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            _prefetched[pageId] = image;
            return image;
        }
        catch (Exception error) when (error is IOException
            or UnauthorizedAccessException
            or NotSupportedException
            or FileFormatException
            or ArgumentException
            or InvalidOperationException
            or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }
}
