using System.Windows;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double PagePixelsPerPaperInch = GeometryLength.DotsPerInch;

    public void ScaleCalibrate(string currentPageId, GeometryPoint start, GeometryPoint end, double enteredFeet)
    {
        if (start == end)
            return;

        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var paperInches = Math.Sqrt((dx * dx) + (dy * dy)) / PagePixelsPerPaperInch;
        Scale(currentPageId, enteredFeet / paperInches);
    }

    public void BeginCalibrate()
    {
        EndCalibrate();
        var pageId = ScalePageId();
        if (string.IsNullOrEmpty(pageId))
            return;

        _calibratePageId = pageId;
        _calibrateStart = null;
        _calibrating = true;
        PreviewMouseLeftButtonDown += OnCalibrateDown;
        PreviewMouseMove += OnCalibrateMove;
        PreviewKeyDown += OnCalibrateKey;
        Cursor = Cursors.Cross;
    }

    private void OnCalibrateDown(object sender, MouseButtonEventArgs e)
    {
        if (!_calibrating || e.ChangedButton != MouseButton.Left)
            return;

        var page = ViewToPage(e.GetPosition(this));
        if (_calibrateStart is null)
        {
            _calibrateStart = page;
            ShowCalibrateLine(page, page);
            e.Handled = true;
            return;
        }

        var start = _calibrateStart.Value;
        var end = CalibrateLine(start, page.X, page.Y);
        var pageId = _calibratePageId;
        e.Handled = true;
        StopCalibrateInput();
        ShowCalibrateLine(start, end);
        if (start == end)
        {
            EndCalibrate();
            return;
        }

        var accepted = CalibrateDialog.TryShow(Window.GetWindow(this), out var feet);
        EndCalibrate();
        if (accepted)
            ScaleCalibrate(pageId, start, end, feet);
    }

    private void OnCalibrateMove(object sender, MouseEventArgs e)
    {
        if (!_calibrating || _calibrateStart is null)
            return;

        var page = ViewToPage(e.GetPosition(this));
        var end = CalibrateLine(_calibrateStart.Value, page.X, page.Y);
        ShowCalibrateLine(_calibrateStart.Value, end);
    }

    private void OnCalibrateKey(object sender, KeyEventArgs e)
    {
        if (!_calibrating || e.Key != Key.Escape)
            return;

        e.Handled = true;
        EndCalibrate();
    }

    private void StopCalibrateInput()
    {
        if (!_calibrating)
            return;

        _calibrating = false;
        PreviewMouseLeftButtonDown -= OnCalibrateDown;
        PreviewMouseMove -= OnCalibrateMove;
        PreviewKeyDown -= OnCalibrateKey;
        Cursor = null;
    }

    private void EndCalibrate()
    {
        StopCalibrateInput();
        _calibrateStart = null;
        _calibratePageId = "";
        if (_calibrateLine is null)
            return;

        SheetCanvas?.Children.Remove(_calibrateLine);
        _calibrateLine = null;
    }
}
