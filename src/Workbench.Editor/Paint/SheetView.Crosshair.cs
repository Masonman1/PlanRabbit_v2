using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _crosshairHooked;

    private bool _crosshairOver;

    private CrosshairMarks? _crosshair;

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        _crosshairOver = true;
        FollowCrosshair(e.GetPosition(this));
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        _crosshairOver = false;
        _crosshair?.Hide();
        base.OnMouseLeave(e);
    }

    private void FollowCrosshair(Point view)
    {
        EnsureCrosshair();
        if (_crosshair is null)
            return;

        if (!_crosshairOver || !CrosshairInside(view))
        {
            _crosshair.Hide();
            return;
        }

        _crosshair.Follow(view.X, view.Y);
    }

    private void EnsureCrosshair()
    {
        if (_crosshairHooked || Content is not Grid grid)
            return;

        _crosshairHooked = true;
        var marks = new CrosshairMarks();
        _crosshair = marks;
        Panel.SetZIndex(marks, 1);
        grid.Children.Add(marks);
        AddHandler(PreviewMouseMoveEvent, new MouseEventHandler(OnCrosshairMove), true);
    }

    private void OnCrosshairMove(object sender, MouseEventArgs e)
    {
        var view = e.GetPosition(this);
        _crosshairOver = CrosshairInside(view);
        FollowCrosshair(view);
    }

    private bool CrosshairInside(Point view)
    {
        return view.X >= 0
            && view.Y >= 0
            && view.X <= ActualWidth
            && view.Y <= ActualHeight;
    }

    // Lines stay in view pixels. The page zoom does not transform them.
    private sealed class CrosshairMarks : FrameworkElement
    {
        private static readonly Pen Pen = CreatePen();

        private double _x;

        private double _y;

        private bool _show;

        public CrosshairMarks()
        {
            IsHitTestVisible = false;
            SnapsToDevicePixels = true;
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;
        }

        public void Follow(double x, double y)
        {
            _x = x;
            _y = y;
            _show = true;
            InvalidateVisual();
        }

        public void Hide()
        {
            if (!_show)
                return;

            _show = false;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (!_show || ActualWidth <= 0 || ActualHeight <= 0)
                return;

            drawingContext.DrawLine(Pen, new Point(0, _y), new Point(ActualWidth, _y));
            drawingContext.DrawLine(Pen, new Point(_x, 0), new Point(_x, ActualHeight));
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            if (_show)
                InvalidateVisual();
        }

        private static Pen CreatePen()
        {
            var pen = new Pen(Brushes.Black, 1);
            pen.Freeze();
            return pen;
        }
    }
}
