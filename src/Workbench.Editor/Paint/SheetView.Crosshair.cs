using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class SheetView
{
    private static readonly Pen CrosshairPen = CreateCrosshairPen();

    private bool _crosshairOver;

    private bool _crosshairSized;

    private double _crosshairX;

    private double _crosshairY;

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        TrackCrosshair(e.GetPosition(this));
        InvalidateLiveOverlay();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        _crosshairOver = false;
        InvalidateLiveOverlay();
        base.OnMouseLeave(e);
    }

    private void TrackCrosshair(Point view)
    {
        EnsureCrosshairSize();
        _crosshairOver = CrosshairInside(view);
        if (!_crosshairOver)
            return;

        _crosshairX = view.X;
        _crosshairY = view.Y;
    }

    private void EnsureCrosshairSize()
    {
        if (_crosshairSized)
            return;

        _crosshairSized = true;
        SizeChanged += (_, _) =>
        {
            _liveMove = false;
            if (_crosshairOver)
                InvalidateOverlay();
        };
    }

    private bool CrosshairInside(Point view)
    {
        return view.X >= 0
            && view.Y >= 0
            && view.X <= ActualWidth
            && view.Y <= ActualHeight;
    }

    // Lines stay in view pixels. The page zoom does not transform them.
    private void PaintCrosshair(DrawingContext drawingContext)
    {
        if (!_crosshairOver || ActualWidth <= 0 || ActualHeight <= 0)
            return;

        if (_pageStroke?.RenderTransform is not Transform transform)
            return;

        var matrix = transform.Value;
        if (!matrix.HasInverse)
            return;

        matrix.Invert();
        drawingContext.PushTransform(new MatrixTransform(matrix));
        drawingContext.DrawLine(CrosshairPen, new Point(0, _crosshairY), new Point(ActualWidth, _crosshairY));
        drawingContext.DrawLine(CrosshairPen, new Point(_crosshairX, 0), new Point(_crosshairX, ActualHeight));
        drawingContext.Pop();
    }

    private static Pen CreateCrosshairPen()
    {
        var pen = new Pen(Brushes.Black, 1);
        pen.Freeze();
        return pen;
    }
}
