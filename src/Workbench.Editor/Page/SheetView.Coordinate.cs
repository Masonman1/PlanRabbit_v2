using System.Windows;
using System.Windows.Media;
using Workbench.Domain;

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
    public GeometryPoint ToPage(Point view)
    {
        if (_pageImage?.RenderTransform?.Inverse is GeneralTransform inverse)
        {
            var page = inverse.Transform(view);
            if (double.IsFinite(page.X) && double.IsFinite(page.Y))
                return new GeometryPoint(page.X, page.Y);
        }

        ReadCalibrateView(out var scale, out var offsetX, out var offsetY);
        return new GeometryPoint((view.X - offsetX) / scale, (view.Y - offsetY) / scale);
    }

    public Point ToView(double x, double y)
    {
        if (_pageImage?.RenderTransform is Transform transform)
        {
            var view = transform.Transform(new Point(x, y));
            if (double.IsFinite(view.X) && double.IsFinite(view.Y))
                return view;
        }

        ReadCalibrateView(out var scale, out var offsetX, out var offsetY);
        return new Point((x * scale) + offsetX, (y * scale) + offsetY);
    }

    private void ReadCalibrateView(out double scale, out double offsetX, out double offsetY)
    {
        scale = 1;
        offsetX = 0;
        offsetY = 0;
        if (_pageImage?.RenderTransform is TransformGroup group
            && group.Children.Count >= 2
            && group.Children[0] is ScaleTransform item
            && group.Children[1] is TranslateTransform move
            && item.ScaleX > 0
            && double.IsFinite(item.ScaleX))
        {
            scale = item.ScaleX;
            offsetX = move.X;
            offsetY = move.Y;
            return;
        }

        if (_view.Scale > 0 && double.IsFinite(_view.Scale))
        {
            scale = _view.Scale;
            offsetX = _view.OffsetX;
            offsetY = _view.OffsetY;
        }
    }
}
