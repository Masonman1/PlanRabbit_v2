using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double OverlayOpacity = 0.45;

    private static readonly int OverlayHook = HookOverlays();

    private readonly List<OverlayView> _overlayViews = new();

    private bool _overlayArmed;

    private bool _overlayBusy;

    private bool _overlayForce;

    private bool _overlaySeenReady;

    private bool _overlayWatching;

    private string _overlaySeenHost = "";

    private ImageSource? _overlaySeenSource;

    private static readonly Dictionary<string, BitmapSource> _overlayDecoded = new(StringComparer.Ordinal);

    private DependencyPropertyDescriptor? _overlaySourceWatch;

    private DependencyPropertyDescriptor? _overlayTransformWatch;

    public string OverlayHostPageId()
    {
        var window = Window.GetWindow(this);
        if (window is not null && window is not MainWindow)
        {
            var field = window.GetType().GetField("_pageId", BindingFlags.Instance | BindingFlags.NonPublic);
            var pageId = field?.GetValue(window) as string ?? "";
            if (pageId.Length > 0)
                return pageId;
        }

        var shown = LastPage.ShownPage();
        if (shown.Length > 0)
            return shown;

        return PageIdOfThisSheet();
    }

    public void ReloadOverlays()
    {
        if (_overlayScaling)
            CancelOverlayScale();

        _overlayForce = true;
        if (_overlayBusy)
        {
            Dispatcher.BeginInvoke(new Action(SyncOverlays), DispatcherPriority.Background);
            return;
        }

        SyncOverlays();
    }

    private static int HookOverlays()
    {
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnOverlaySheetLoaded));
        return 0;
    }

    private static void OnOverlaySheetLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not SheetView sheet || sheet._overlayArmed)
            return;

        _ = OverlayHook;
        _ = OverlayScaleHook;
        sheet._overlayArmed = true;
        sheet.LayoutUpdated += (_, _) => sheet.SyncOverlays();
        sheet.SyncOverlays();
    }

    private void SyncOverlays()
    {
        if (_overlayBusy)
            return;

        _overlayBusy = true;
        try
        {
            WatchOverlayImage();
            var host = OverlayHostPageId();
            var source = _pageImage?.Source;
            var same = _overlaySeenReady
                && !_overlayForce
                && string.Equals(host, _overlaySeenHost, StringComparison.Ordinal)
                && ReferenceEquals(source, _overlaySeenSource);
            if (same)
                return;

            if (_overlayScaling
                && _overlaySeenReady
                && (!string.Equals(host, _overlaySeenHost, StringComparison.Ordinal)
                    || !ReferenceEquals(source, _overlaySeenSource)))
                CancelOverlayScale();

            _overlayForce = false;
            _overlaySeenReady = true;
            _overlaySeenHost = host;
            _overlaySeenSource = source;
            if (host.Length == 0 || source is null)
            {
                ClearOverlayViews();
                return;
            }

            LoadOverlayViews(host);
        }
        finally
        {
            _overlayBusy = false;
        }
    }

    private void LoadOverlayViews(string host)
    {
        ClearOverlayViews();
        if (SheetCanvas is null)
            return;

        IReadOnlyList<PageOverlayRow> rows;
        try
        {
            rows = new PageOverlay().ForHost(host);
        }
        catch (Exception)
        {
            return;
        }

        var tinted = new Dictionary<string, BitmapSource>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row.Id.Length == 0 || row.SourcePath.Length == 0 || !TryOverlayColor(row.Color, out var color))
                continue;

            var key = row.SourcePageId + "\n" + row.Color;
            if (!tinted.TryGetValue(key, out var bitmap))
            {
                var sourceKey = JobStore.OpenFolder + "\n" + row.SourcePageId + "\n" + row.SourcePath;
                if (!_overlayDecoded.TryGetValue(sourceKey, out var source))
                {
                    try
                    {
                        if (row.SourcePageId.Length == 0)
                            continue;

                        source = MainWindow.DecodeSheetFrame(row.SourcePath);
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    if (source is null)
                        continue;

                    _overlayDecoded[sourceKey] = source;
                }

                try
                {
                    bitmap = TintOverlay(source, color);
                }
                catch (Exception)
                {
                    continue;
                }

                if (bitmap is null)
                    continue;

                tinted[key] = bitmap;
            }

            var image = new Image
            {
                Source = bitmap,
                Width = bitmap.PixelWidth,
                Height = bitmap.PixelHeight,
                Stretch = Stretch.Fill,
                IsHitTestVisible = false,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
            Canvas.SetLeft(image, 0);
            Canvas.SetTop(image, 0);
            Panel.SetZIndex(image, 0);
            SheetCanvas.Children.Add(image);
            _overlayViews.Add(new OverlayView
            {
                Row = row,
                Image = image,
                PixelWidth = bitmap.PixelWidth,
                PixelHeight = bitmap.PixelHeight,
                Placement = OverlayPlacement.FromRow(row)
            });
        }

        ApplyOverlayView();
    }

    private void ClearOverlayViews()
    {
        if (SheetCanvas is not null)
        {
            foreach (var item in _overlayViews)
                SheetCanvas.Children.Remove(item.Image);
        }

        _overlayViews.Clear();
        _overlayTarget = null;
    }

    private void ApplyOverlayView()
    {
        var view = _pageImage?.RenderTransform;
        foreach (var item in _overlayViews)
        {
            if (item.RotateTransform is null || item.ScaleTransform is null || item.MoveTransform is null || item.PageSpace is null)
            {
                item.RotateTransform = new RotateTransform();
                item.ScaleTransform = new ScaleTransform();
                item.MoveTransform = new TranslateTransform();
                item.PageSpace = new TransformGroup();
                item.PageSpace.Children.Add(item.RotateTransform);
                item.PageSpace.Children.Add(item.ScaleTransform);
                item.PageSpace.Children.Add(item.MoveTransform);
                item.ViewTransform = null;
            }

            var placement = item.Placement;
            var angle = double.IsFinite(placement.Angle) ? placement.Angle : 0;
            item.RotateTransform.Angle = angle;
            item.RotateTransform.CenterX = placement.AnchorX;
            item.RotateTransform.CenterY = placement.AnchorY;
            item.ScaleTransform.ScaleX = placement.ScaleX;
            item.ScaleTransform.ScaleY = placement.ScaleY;
            item.ScaleTransform.CenterX = placement.AnchorX;
            item.ScaleTransform.CenterY = placement.AnchorY;
            item.MoveTransform.X = placement.SheetX - placement.AnchorX;
            item.MoveTransform.Y = placement.SheetY - placement.AnchorY;
            if (item.Image.RenderTransform is null || !ReferenceEquals(item.ViewTransform, view))
            {
                if (item.Image.RenderTransform is TransformGroup existing)
                    existing.Children.Remove(item.PageSpace);

                var group = new TransformGroup();
                group.Children.Add(item.PageSpace);
                if (view?.Clone() is Transform copy)
                    group.Children.Add(copy);

                item.ViewTransform = view;
                item.Image.RenderTransform = group;
            }
        }
    }

    private void WatchOverlayImage()
    {
        if (_overlayWatching || _pageImage is null)
            return;

        _overlayWatching = true;
        _overlaySourceWatch = DependencyPropertyDescriptor.FromProperty(Image.SourceProperty, typeof(Image));
        _overlayTransformWatch = DependencyPropertyDescriptor.FromProperty(UIElement.RenderTransformProperty, typeof(Image));
        _overlaySourceWatch.AddValueChanged(_pageImage, OnOverlayImageChanged);
        _overlayTransformWatch.AddValueChanged(_pageImage, OnOverlayTransformChanged);
    }

    private void OnOverlayImageChanged(object? sender, EventArgs e)
    {
        SyncOverlays();
    }

    private void OnOverlayTransformChanged(object? sender, EventArgs e)
    {
        if (_overlayBusy)
            return;

        ApplyOverlayView();
    }

    private OverlayView? HitOverlay(Point page, OverlayView? only)
    {
        for (var i = _overlayViews.Count - 1; i >= 0; i--)
        {
            var item = _overlayViews[i];
            if (only is not null && !ReferenceEquals(item, only))
                continue;

            var source = item.Placement.ToSource(page);
            if (source.X >= 0
                && source.Y >= 0
                && source.X <= item.PixelWidth
                && source.Y <= item.PixelHeight)
                return item;
        }

        return null;
    }

    private static BitmapSource? TintOverlay(BitmapSource source, Color color)
    {
        if (source.PixelWidth <= 0 || source.PixelHeight <= 0)
            return null;

        BitmapSource frame = source;
        if (frame.Format != PixelFormats.Bgra32)
        {
            var converted = new FormatConvertedBitmap();
            converted.BeginInit();
            converted.Source = frame;
            converted.DestinationFormat = PixelFormats.Bgra32;
            converted.EndInit();
            frame = converted;
        }

        var width = frame.PixelWidth;
        var height = frame.PixelHeight;
        var stride = checked(width * 4);
        var pixels = new byte[checked(stride * (long)height)];
        frame.CopyPixels(pixels, stride, 0);
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var blue = pixels[i];
            var green = pixels[i + 1];
            var red = pixels[i + 2];
            var alpha = pixels[i + 3];
            var luma = (red * 54 + green * 183 + blue * 19) >> 8;
            var ink = 255 - luma;
            if (alpha < 255)
                ink = ink * alpha / 255;

            var outAlpha = (int)Math.Round(ink * OverlayOpacity);
            pixels[i] = color.B;
            pixels[i + 1] = color.G;
            pixels[i + 2] = color.R;
            pixels[i + 3] = (byte)Math.Clamp(outAlpha, 0, 255);
        }

        var dpiX = frame.DpiX > 0 && double.IsFinite(frame.DpiX) ? frame.DpiX : 96;
        var dpiY = frame.DpiY > 0 && double.IsFinite(frame.DpiY) ? frame.DpiY : 96;
        var bitmap = BitmapSource.Create(
            width,
            height,
            dpiX,
            dpiY,
            PixelFormats.Bgra32,
            null,
            pixels,
            stride);
        bitmap.Freeze();
        return bitmap;
    }

    private static bool TryOverlayColor(string text, out Color color)
    {
        color = default;
        if (text.Length != 7 || text[0] != '#')
            return false;

        if (!byte.TryParse(text.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var red))
            return false;

        if (!byte.TryParse(text.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var green))
            return false;

        if (!byte.TryParse(text.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var blue))
            return false;

        color = Color.FromRgb(red, green, blue);
        return true;
    }

    private sealed class OverlayView
    {
        public required PageOverlayRow Row { get; init; }

        public required Image Image { get; init; }

        public int PixelWidth { get; init; }

        public int PixelHeight { get; init; }

        public OverlayPlacement Placement { get; set; }

        public RotateTransform? RotateTransform { get; set; }

        public ScaleTransform? ScaleTransform { get; set; }

        public TranslateTransform? MoveTransform { get; set; }

        public TransformGroup? PageSpace { get; set; }

        public Transform? ViewTransform { get; set; }
    }
}
