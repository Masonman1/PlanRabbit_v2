using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class SheetView
{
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
