using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double OverlayOpacity = 0.45;

    private const double OverlayCardGap = 16;

    private static readonly int OverlayHook = HookOverlays();

    private readonly List<OverlayView> _overlayViews = new();

    private bool _overlayArmed;

    private bool _overlayBusy;

    private bool _overlayForce;

    private bool _overlayScaling;

    private bool _overlaySeenReady;

    private bool _overlayWatching;

    private int _overlayStep;

    private string _overlaySeenHost = "";

    private string? _overlaySession;

    private ImageSource? _overlaySeenSource;

    private OverlayView? _overlayTarget;

    private OverlayPlacement _overlayRevert;

    private OverlayPlacement _overlayLocked;

    private Point _overlayGrab;

    private Point _overlaySecond;

    private Border? _overlayCard;

    private TextBlock? _overlayText;

    private Window? _overlayWindow;

    private DependencyPropertyDescriptor? _overlaySourceWatch;

    private DependencyPropertyDescriptor? _overlayTransformWatch;

    public bool OverlayScaling => _overlayScaling;

    public string OverlayHostPageId()
    {
        var id = PageIdOfThisSheet();
        if (id.Length > 0)
            return id;

        var window = Window.GetWindow(this);
        if (window is null || window is MainWindow)
            return "";

        var field = window.GetType().GetField("_pageId", BindingFlags.Instance | BindingFlags.NonPublic);
        return field?.GetValue(window) as string ?? "";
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

    public void BeginOverlayScale()
    {
        if (OverlayHostPageId().Length == 0)
            return;

        if (_overlayScaling)
            CancelOverlayScale();

        _overlaySession = Session;
        Session = "overlay";
        _overlayScaling = true;
        _overlayStep = 0;
        _overlayTarget = null;
        HookOverlayKeys();
        ShowOverlayCard(new Point(OverlayCardGap, OverlayCardGap));
    }

    public void CancelOverlayScale()
    {
        if (!_overlayScaling)
            return;

        if (_overlayTarget is not null)
            _overlayTarget.Placement = _overlayRevert;

        EndOverlayScale();
        ApplyOverlayView();
    }

    private static int HookOverlays()
    {
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnOverlaySheetLoaded));
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            UIElement.PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler(OnOverlayDown));
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            UIElement.PreviewMouseMoveEvent,
            new MouseEventHandler(OnOverlayMove));
        return 0;
    }

    private static void OnOverlaySheetLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not SheetView sheet || sheet._overlayArmed)
            return;

        _ = OverlayHook;
        sheet._overlayArmed = true;
        sheet.LayoutUpdated += (_, _) => sheet.SyncOverlays();
        sheet.SyncOverlays();
    }

    private static void OnOverlayDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not SheetView sheet || !sheet._overlayScaling || e.Handled || e.ChangedButton != MouseButton.Left)
            return;

        sheet.AcceptOverlayPoint(e.GetPosition(sheet));
        e.Handled = true;
    }

    private static void OnOverlayMove(object sender, MouseEventArgs e)
    {
        if (sender is not SheetView sheet || !sheet._overlayScaling)
            return;

        var view = e.GetPosition(sheet);
        sheet.TrackOverlay(view);
        sheet.ShowOverlayCard(view);
    }

    private void AcceptOverlayPoint(Point view)
    {
        if (!TryOverlayPage(view, out var page))
            return;

        if (_overlayStep == 0)
        {
            var hit = HitOverlay(page, null);
            if (hit is null)
                return;

            _overlayTarget = hit;
            _overlayRevert = hit.Placement;
            _overlayGrab = hit.Placement.ToSource(page);
            _overlayStep = 1;
            hit.Placement = _overlayRevert.WithGrab(_overlayGrab, page);
            ApplyOverlayView();
            ShowOverlayCard(view);
            return;
        }

        if (_overlayTarget is null)
            return;

        if (_overlayStep == 1)
        {
            var locked = _overlayRevert.Rebase(_overlayGrab, page);
            _overlayTarget.Placement = locked;
            _overlayLocked = locked;
            _overlayStep = 2;
            ApplyOverlayView();
            ShowOverlayCard(view);
            return;
        }

        if (_overlayStep == 2)
        {
            if (HitOverlay(page, _overlayTarget) is null)
                return;

            var second = _overlayTarget.Placement.ToSource(page);
            if (OverlayPlacement.Distance(_overlayLocked.AnchorX, _overlayLocked.AnchorY, second.X, second.Y) <= 0)
                return;

            _overlaySecond = second;
            _overlayStep = 3;
            ShowOverlayCard(view);
            return;
        }

        if (_overlayStep != 3)
            return;

        if (!_overlayLocked.TryScale(_overlaySecond, page, out var scaled))
            return;

        _overlayTarget.Placement = scaled;
        ApplyOverlayView();
        try
        {
            new PageOverlay().Lock(
                _overlayTarget.Row.Id,
                _overlayLocked.AnchorX,
                _overlayLocked.AnchorY,
                _overlayLocked.SheetX,
                _overlayLocked.SheetY,
                _overlaySecond.X,
                _overlaySecond.Y,
                page.X,
                page.Y);
        }
        catch (Exception error)
        {
            MessageBox.Show(Window.GetWindow(this), error.Message, "Overlay", MessageBoxButton.OK, MessageBoxImage.Warning);
            CancelOverlayScale();
            return;
        }

        var host = OverlayHostPageId();
        EndOverlayScale();
        var main = HostWindow();
        if (main is not null)
            main.ShowStoredOverlays(host);
        else
            ReloadOverlays();
    }

    private void TrackOverlay(Point view)
    {
        if (_overlayTarget is null || !TryOverlayPage(view, out var page))
            return;

        if (_overlayStep == 1)
        {
            _overlayTarget.Placement = _overlayRevert.WithGrab(_overlayGrab, page);
            ApplyOverlayView();
            return;
        }

        if (_overlayStep == 3 && _overlayLocked.TryScale(_overlaySecond, page, out var scaled))
        {
            _overlayTarget.Placement = scaled;
            ApplyOverlayView();
        }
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

        var frames = new FrameCache();
        var tinted = new Dictionary<string, BitmapSource>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row.Id.Length == 0 || row.SourcePath.Length == 0 || !TryOverlayColor(row.Color, out var color))
                continue;

            var key = row.SourcePageId + "\n" + row.Color;
            if (!tinted.TryGetValue(key, out var bitmap))
            {
                BitmapSource? source;
                try
                {
                    source = frames.Open(row.SourcePageId, row.SourcePath);
                }
                catch (Exception)
                {
                    continue;
                }

                if (source is null)
                    continue;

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
            if (item.ScaleTransform is null || item.MoveTransform is null || item.PageSpace is null)
            {
                item.ScaleTransform = new ScaleTransform();
                item.MoveTransform = new TranslateTransform();
                item.PageSpace = new TransformGroup();
                item.PageSpace.Children.Add(item.ScaleTransform);
                item.PageSpace.Children.Add(item.MoveTransform);
            }

            var placement = item.Placement;
            item.ScaleTransform.ScaleX = placement.Scale;
            item.ScaleTransform.ScaleY = placement.Scale;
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

    private bool TryOverlayPage(Point view, out Point page)
    {
        var point = ViewToPage(view);
        page = new Point(point.X, point.Y);
        return double.IsFinite(page.X) && double.IsFinite(page.Y);
    }

    private void EndOverlayScale()
    {
        _overlayScaling = false;
        _overlayStep = 0;
        _overlayTarget = null;
        if (_overlayCard is not null)
            _overlayCard.Visibility = Visibility.Collapsed;

        Dispatcher.BeginInvoke(new Action(RestoreOverlaySession), DispatcherPriority.Background);
    }

    private void RestoreOverlaySession()
    {
        if (_overlayScaling || Session != "overlay")
            return;

        Session = _overlaySession;
    }

    private void HookOverlayKeys()
    {
        var window = Window.GetWindow(this);
        if (window is null || ReferenceEquals(window, _overlayWindow))
            return;

        if (_overlayWindow is not null)
            _overlayWindow.PreviewKeyDown -= OnOverlaySheetKey;

        _overlayWindow = window;
        _overlayWindow.PreviewKeyDown += OnOverlaySheetKey;
    }

    private void OnOverlaySheetKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Escape || !_overlayScaling)
            return;

        CancelOverlayScale();
        e.Handled = true;
    }

    private void ShowOverlayCard(Point view)
    {
        if (Content is not Grid grid)
            return;

        if (_overlayCard is null)
        {
            _overlayText = new TextBlock
            {
                Foreground = Brushes.Black,
                VerticalAlignment = VerticalAlignment.Top
            };
            _overlayCard = new Border
            {
                Background = Brushes.White,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
                Child = _overlayText
            };
            Panel.SetZIndex(_overlayCard, 5);
            grid.Children.Add(_overlayCard);
        }

        if (_overlayText is null)
            return;

        var text = OverlayCardText();
        var size = _overlayCard.DesiredSize;
        if (_overlayText.Text != text || size.Width <= 0 || size.Height <= 0)
        {
            _overlayText.Text = text;
            _overlayCard.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            size = _overlayCard.DesiredSize;
        }

        _overlayText.Text = text;
        _overlayCard.Visibility = Visibility.Visible;
        _overlayCard.Margin = OverlayCardOffset(view, size);
    }

    private string OverlayCardText()
    {
        return _overlayStep switch
        {
            0 => "Click a point on the overlay",
            1 => "Click the sheet where that point belongs",
            2 => "Click a second point on the overlay",
            _ => "Click where that second point belongs"
        };
    }

    private Thickness OverlayCardOffset(Point view, Size size)
    {
        var x = view.X + OverlayCardGap;
        var y = view.Y + OverlayCardGap;
        var width = ActualWidth;
        var height = ActualHeight;
        if (width > 0 && x + size.Width > width)
            x = view.X - OverlayCardGap - size.Width;

        if (height > 0 && y + size.Height > height)
            y = view.Y - OverlayCardGap - size.Height;

        if (x < 0)
            x = 0;

        if (y < 0)
            y = 0;

        return new Thickness(x, y, 0, 0);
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

    private readonly record struct OverlayPlacement(double AnchorX, double AnchorY, double SheetX, double SheetY, double Scale)
    {
        public static OverlayPlacement Identity => new(0, 0, 0, 0, 1);

        public static OverlayPlacement FromRow(PageOverlayRow row)
        {
            if (!row.Locked)
                return Identity;

            var overlayX1 = row.OverlayX1 ?? 0;
            var overlayY1 = row.OverlayY1 ?? 0;
            var sheetX1 = row.SheetX1 ?? 0;
            var sheetY1 = row.SheetY1 ?? 0;
            var overlayX2 = row.OverlayX2 ?? 0;
            var overlayY2 = row.OverlayY2 ?? 0;
            var sheetX2 = row.SheetX2 ?? 0;
            var sheetY2 = row.SheetY2 ?? 0;
            var source = Distance(overlayX1, overlayY1, overlayX2, overlayY2);
            var sheet = Distance(sheetX1, sheetY1, sheetX2, sheetY2);
            if (source <= 0 || sheet <= 0 || !double.IsFinite(source) || !double.IsFinite(sheet))
                return Identity;

            return new OverlayPlacement(overlayX1, overlayY1, sheetX1, sheetY1, sheet / source);
        }

        public Point ToSource(Point host)
        {
            var scale = Scale <= 0 || !double.IsFinite(Scale) ? 1 : Scale;
            return new Point(
                AnchorX + ((host.X - SheetX) / scale),
                AnchorY + ((host.Y - SheetY) / scale));
        }

        public OverlayPlacement WithGrab(Point grab, Point mouseHost)
        {
            var scale = Scale <= 0 || !double.IsFinite(Scale) ? 1 : Scale;
            return new OverlayPlacement(
                AnchorX,
                AnchorY,
                mouseHost.X - (scale * (grab.X - AnchorX)),
                mouseHost.Y - (scale * (grab.Y - AnchorY)),
                scale);
        }

        public OverlayPlacement Rebase(Point grab, Point sheetPoint)
        {
            var scale = Scale <= 0 || !double.IsFinite(Scale) ? 1 : Scale;
            return new OverlayPlacement(grab.X, grab.Y, sheetPoint.X, sheetPoint.Y, scale);
        }

        public bool TryScale(Point secondSource, Point mouseHost, out OverlayPlacement scaled)
        {
            scaled = this;
            var source = Distance(AnchorX, AnchorY, secondSource.X, secondSource.Y);
            var sheet = Distance(SheetX, SheetY, mouseHost.X, mouseHost.Y);
            if (source <= 0 || sheet <= 0 || !double.IsFinite(source) || !double.IsFinite(sheet))
                return false;

            scaled = new OverlayPlacement(AnchorX, AnchorY, SheetX, SheetY, sheet / source);
            return true;
        }

        public static double Distance(double x1, double y1, double x2, double y2)
        {
            var dx = x2 - x1;
            var dy = y2 - y1;
            var distance = Math.Sqrt((dx * dx) + (dy * dy));
            return double.IsFinite(distance) ? distance : 0;
        }
    }

    private sealed class OverlayView
    {
        public required PageOverlayRow Row { get; init; }

        public required Image Image { get; init; }

        public int PixelWidth { get; init; }

        public int PixelHeight { get; init; }

        public OverlayPlacement Placement { get; set; }

        public ScaleTransform? ScaleTransform { get; set; }

        public TranslateTransform? MoveTransform { get; set; }

        public TransformGroup? PageSpace { get; set; }

        public Transform? ViewTransform { get; set; }
    }
}
