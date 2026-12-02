using System.IO;
using System.Windows;
using System.Windows.Input;
using Workbench.Data;

namespace Workbench.Editor;

public static class PageFitPan
{
    public const string Pan = "pan";

    public static bool TryFit(
        double viewWidth,
        double viewHeight,
        int pixelWidth,
        int pixelHeight,
        out PageViewTransform transform)
    {
        transform = default;
        if (viewWidth <= 0 || viewHeight <= 0 || pixelWidth <= 0 || pixelHeight <= 0)
            return false;

        var scale = Math.Min(viewWidth / pixelWidth, viewHeight / pixelHeight);
        if (!double.IsFinite(scale) || scale <= 0)
            return false;

        transform = new PageViewTransform(
            scale,
            (viewWidth - pixelWidth * scale) / 2,
            (viewHeight - pixelHeight * scale) / 2);
        return true;
    }

    public static bool FitsOnDoubleClick(string? session)
    {
        return string.IsNullOrEmpty(session) || session == Pan;
    }

    public static bool Scrolls(MouseButton button)
    {
        return button == MouseButton.Middle;
    }
}

public partial class SheetView
{
    private bool _fitWhenSized;

    private bool _viewHooked;

    private bool _panning;

    private Point _panPoint;

    private Window? _host;

    private string? _openPlace;

    public string? Session { get; set; }

    public void OpenPage(string pageId, string tiffPath)
    {
        var place = MainWindow.SheetPlace(pageId, tiffPath);
        if (place is null)
            return;

        var source = MainWindow.DecodeSheetFrame(_folder, tiffPath);
        if (source is null)
            return;

        _openPlace = place;
        ShowPageBitmap(source);
        FitRaster();
    }

    protected override void OnInitialized(EventArgs e)
    {
        base.OnInitialized(e);
        if (_viewHooked)
            return;

        _viewHooked = true;
        Loaded += OnViewLoaded;
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (_fitWhenSized)
            FitRaster();
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        if (!PageFitPan.Scrolls(e.ChangedButton) || _shown is null || _framingBand)
        {
            base.OnPreviewMouseDown(e);
            return;
        }

        _panning = true;
        _panPoint = e.GetPosition(this);
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        if (!_panning || e.MiddleButton != MouseButtonState.Pressed)
        {
            base.OnPreviewMouseMove(e);
            return;
        }

        var point = e.GetPosition(this);
        PanBy(point.X - _panPoint.X, point.Y - _panPoint.Y);
        _panPoint = point;
        e.Handled = true;
    }

    protected override void OnPreviewMouseUp(MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle || !_panning)
        {
            base.OnPreviewMouseUp(e);
            return;
        }

        _panning = false;
        if (IsMouseCaptured)
            ReleaseMouseCapture();

        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _panning = false;
        base.OnLostMouseCapture(e);
    }

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        if (_shown is null || _framingBand || e.Delta == 0)
        {
            base.OnPreviewMouseWheel(e);
            return;
        }

        var point = e.GetPosition(this);
        WheelZoom(point.X, point.Y, e.Delta);
        e.Handled = true;
    }

    protected override void OnPreviewMouseDoubleClick(MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left
            || _shown is null
            || _framingBand
            || ArmedToolId == LinearToolId
            || !PageFitPan.FitsOnDoubleClick(Session))
        {
            base.OnPreviewMouseDoubleClick(e);
            return;
        }

        if (DoubleClickEditsGeometry(e))
        {
            base.OnPreviewMouseDoubleClick(e);
            return;
        }

        FitRaster();
        e.Handled = true;
    }

    private bool DoubleClickEditsGeometry(MouseButtonEventArgs e)
    {
        if (ArmedToolId.Length > 0)
            return false;

        var view = e.GetPosition(this);
        if (_calibrating || OnLegendOverlay(view))
            return false;

        var page = ViewToPage(view);
        if (HitEditVertex(page.X, page.Y, out _, out _))
            return true;

        return HitInsertEdge(page.X, page.Y, out _, out _, out _);
    }

    private void OnViewLoaded(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (!ReferenceEquals(window, _host))
        {
            if (_host is not null)
                _host.Activated -= OnHostActivated;

            _host = window;
            if (_host is not null)
                _host.Activated += OnHostActivated;
        }

        OpenShownPage();
    }

    private void OnHostActivated(object? sender, EventArgs e)
    {
        OpenShownPage();
    }

    private void OpenShownPage()
    {
        var folder = _folder;
        var pageId = LastPage.ShownPage(MainShownTabPageId());
        if (string.IsNullOrEmpty(pageId) || folder.Length == 0)
            return;

        string? filePath = null;
        try
        {
            foreach (var page in new PageStore().ListFor(folder))
            {
                if (page.Id != pageId)
                    continue;

                filePath = page.FilePath;
                break;
            }
        }
        catch (Exception)
        {
            return;
        }

        // Loaded and Activated call this. A missing page file is skipped.
        var fullPath = JobStore.JobFileFor(folder, filePath);
        if (fullPath.Length == 0 || !File.Exists(fullPath))
            return;

        var place = MainWindow.SheetPlace(pageId, fullPath);
        if (place is null || place == _openPlace)
            return;

        OpenPage(pageId, fullPath);
    }
}
