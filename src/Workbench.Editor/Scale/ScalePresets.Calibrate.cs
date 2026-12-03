using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _calibrating;

    private string _calibratePageId = "";

    private GeometryPoint? _calibrateStart;

    private Line? _calibrateLine;

    // Ortho on locks this segment to the same angles as the rubber band. The origin is the calibrate start.
    public GeometryPoint CalibrateLine(GeometryPoint start, double x, double y)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(start.X) || !double.IsFinite(start.Y))
            return new GeometryPoint(x, y);

        return Ortho(start, x, y);
    }

    private void ShowCalibrateLine(GeometryPoint start, GeometryPoint end)
    {
        if (SheetCanvas is null)
            return;

        if (_calibrateLine is null)
        {
            _calibrateLine = new Line
            {
                Stroke = Brushes.Black,
                IsHitTestVisible = false
            };
            Panel.SetZIndex(_calibrateLine, 1);
            SheetCanvas.Children.Add(_calibrateLine);
        }

        ReadCalibrateView(out var scale, out _, out _);
        _calibrateLine.StrokeThickness = 1 / scale;
        _calibrateLine.X1 = start.X;
        _calibrateLine.Y1 = start.Y;
        _calibrateLine.X2 = end.X;
        _calibrateLine.Y2 = end.Y;
        if (_pageImage?.RenderTransform is Transform transform)
            _calibrateLine.RenderTransform = transform;
    }
}
