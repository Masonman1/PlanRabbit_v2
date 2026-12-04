using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private StoredGeometry? _storedGeometry;

    private string _storedStamp = "";

    private double _storedScale = double.NaN;

    private bool _storedStampHeld;

    private bool _storedCatchQueued;

    private bool _liveMove;

    private void InvalidateOverlay()
    {
        _pageStroke?.InvalidateVisual();
    }

    private void BeginLiveOverlay()
    {
        if (_pageStroke is null || _pageStroke.Visibility != Visibility.Visible)
            return;

        _liveMove = true;
    }

    private void InvalidateLiveOverlay()
    {
        BeginLiveOverlay();
        InvalidateOverlay();
    }

    private void PaintOverlay(DrawingContext drawingContext)
    {
        NotePaintedHover();
        PaintLiveSection(drawingContext);
        PaintMarchingAnts(drawingContext);
        PaintHover(drawingContext);
        PaintSelectWindow(drawingContext);
        PaintVertices(drawingContext);
        PaintDraft(drawingContext);
        PaintToolGhost(drawingContext);
        PaintCrosshair(drawingContext);
        DriveMarch(Selection.Count > 0);
    }

    private void QueueStoredPicture()
    {
        if (_liveMove)
        {
            _liveMove = false;
            RefreshDraggedSection();
            return;
        }

        if (_storedCatchQueued)
            return;

        _storedCatchQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(CatchStoredPicture));
    }

    private void CatchStoredPicture()
    {
        _storedCatchQueued = false;
        if (_storedGeometry is null || _pageStroke is null || _pageStroke.Visibility != Visibility.Visible)
            return;

        var scale = ViewScale();
        var stamp = StoredStamp();
        var geometryChanged = !_storedStampHeld || stamp != _storedStamp;
        if (geometryChanged)
            RebuildSnapCandidates();
        else
            RefreshDraggedSection();

        if (!geometryChanged && ScaleMatches(scale))
            return;

        _storedStamp = stamp;
        _storedScale = scale;
        _storedStampHeld = true;
        _storedGeometry.InvalidateVisual();
    }

    private bool ScaleMatches(double scale)
    {
        if (!_storedStampHeld || !double.IsFinite(scale) || !double.IsFinite(_storedScale))
            return false;

        var span = Math.Max(1, Math.Abs(scale));
        return Math.Abs(scale - _storedScale) <= 1e-9 * span;
    }

    private string StoredStamp()
    {
        var text = new StringBuilder();
        text.Append(_lineWidth.ToString("R", CultureInfo.InvariantCulture));
        text.Append('\n');
        if (_mode == SheetMode.VertexDrag && _vertexDragSection is GeometrySection owned)
        {
            text.Append('d');
            text.Append(RuntimeHelpers.GetHashCode(owned));
        }

        text.Append('\n');
        var color = ReadSectionColor();
        foreach (var section in Sections)
        {
            text.Append(RuntimeHelpers.GetHashCode(section));
            text.Append(section.Closed ? '1' : '0');
            text.Append(Selection.Contains(section) ? 's' : 'u');
            text.Append(color.Hidden(section) ? 'h' : 'v');
            var ink = color.Color(section);
            text.Append(ink is null ? 0 : RuntimeHelpers.GetHashCode(ink));
            text.Append(':');
            foreach (var point in section.Points)
            {
                text.Append(point.X.ToString("R", CultureInfo.InvariantCulture));
                text.Append(',');
                text.Append(point.Y.ToString("R", CultureInfo.InvariantCulture));
                text.Append(';');
            }

            foreach (var flag in section.EdgeFlags)
                text.Append(flag.Flag ? '1' : '0');

            text.Append('|');
        }

        return text.ToString();
    }

    private bool LiveOwns(GeometrySection section)
    {
        return _mode == SheetMode.VertexDrag && ReferenceEquals(section, _vertexDragSection);
    }

    private void EnsureStoredGeometry()
    {
        if (SheetCanvas is null || _storedGeometry is not null)
            return;

        var stored = new StoredGeometry(this);
        Canvas.SetLeft(stored, 0);
        Canvas.SetTop(stored, 0);
        Panel.SetZIndex(stored, 1);
        if (_pageStroke is not null)
        {
            var index = SheetCanvas.Children.IndexOf(_pageStroke);
            if (index >= 0)
                SheetCanvas.Children.Insert(index, stored);
            else
                SheetCanvas.Children.Add(stored);
        }
        else
            SheetCanvas.Children.Add(stored);

        _storedGeometry = stored;
    }

    private void FollowStoredGeometry()
    {
        if (_storedGeometry is null || _pageStroke is null)
            return;

        if (_pageStroke.Visibility != Visibility.Visible)
            _liveMove = false;

        _storedGeometry.Width = _pageStroke.Width;
        _storedGeometry.Height = _pageStroke.Height;
        if (!ReferenceEquals(_storedGeometry.RenderTransform, _pageStroke.RenderTransform))
            _storedGeometry.RenderTransform = _pageStroke.RenderTransform;

        _storedGeometry.Visibility = _pageStroke.Visibility;
    }

    private sealed class StoredGeometry : FrameworkElement
    {
        private readonly SheetView _sheet;

        public StoredGeometry(SheetView sheet)
        {
            _sheet = sheet;
            IsHitTestVisible = false;
            SnapsToDevicePixels = true;
            Visibility = Visibility.Collapsed;
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            _sheet.PaintSections(drawingContext);
        }
    }
}
