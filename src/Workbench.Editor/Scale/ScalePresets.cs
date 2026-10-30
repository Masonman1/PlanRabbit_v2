using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Workbench.Domain;

namespace Workbench.Editor;

public readonly record struct ScalePreset(string Family, string Label, double FeetPerPaperInch)
{
    public string Caption => string.IsNullOrEmpty(Family) ? Label : Family + " " + Label;
}

public static class ScalePresets
{
    private static readonly Regex MixedFeet = new(
        @"^(?:(?<whole>\d+)\s*[-\s]\s*)?(?<num>\d+)\s*/\s*(?<den>\d+)$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex DigitFeet = new(
        @"^(?:\d+\.\d+|\d+|\.\d+)$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    // Feet per paper inch. An architectural paper-inch fraction stands for one foot.
    public static IReadOnlyList<ScalePreset> Architectural { get; } = new ScalePreset[]
    {
        Preset("Architectural", "3\" = 1' 0\"", 1d / 3d),
        Preset("Architectural", "1 1/2\" = 1' 0\"", 2d / 3d),
        Preset("Architectural", "1\" = 1' 0\"", 1d),
        Preset("Architectural", "3/4\" = 1' 0\"", 4d / 3d),
        Preset("Architectural", "1/2\" = 1' 0\"", 2d),
        Preset("Architectural", "3/8\" = 1' 0\"", 8d / 3d),
        Preset("Architectural", "1/4\" = 1' 0\"", 4d),
        Preset("Architectural", "3/16\" = 1' 0\"", 16d / 3d),
        Preset("Architectural", "1/8\" = 1' 0\"", 8d),
        Preset("Architectural", "3/32\" = 1' 0\"", 32d / 3d),
        Preset("Architectural", "1/16\" = 1' 0\"", 16d),
        Preset("Architectural", "1/32\" = 1' 0\"", 32d)
    };

    public static IReadOnlyList<ScalePreset> Engineer { get; } = new ScalePreset[]
    {
        Preset("Engineer", "1\" = 10'", 10d),
        Preset("Engineer", "1\" = 20'", 20d),
        Preset("Engineer", "1\" = 30'", 30d),
        Preset("Engineer", "1\" = 40'", 40d),
        Preset("Engineer", "1\" = 50'", 50d),
        Preset("Engineer", "1\" = 60'", 60d),
        Preset("Engineer", "1\" = 100'", 100d)
    };

    public static IReadOnlyList<ScalePreset> Ratio { get; } = new ScalePreset[]
    {
        Preset("Ratio", "1:1", 1d / 12d),
        Preset("Ratio", "1:2", 2d / 12d),
        Preset("Ratio", "1:5", 5d / 12d),
        Preset("Ratio", "1:10", 10d / 12d),
        Preset("Ratio", "1:20", 20d / 12d),
        Preset("Ratio", "1:50", 50d / 12d),
        Preset("Ratio", "1:100", 100d / 12d),
        Preset("Ratio", "1:200", 200d / 12d),
        Preset("Ratio", "1:500", 500d / 12d),
        Preset("Ratio", "1:1000", 1000d / 12d)
    };

    public static bool TryFeet(string? text, out double feet)
    {
        feet = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var value = text.Trim();
        var mixed = MixedFeet.Match(value);
        if (mixed.Success)
        {
            if (!long.TryParse(mixed.Groups["den"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var den) || den <= 0)
                return false;

            if (!long.TryParse(mixed.Groups["num"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var num))
                return false;

            var whole = 0L;
            if (mixed.Groups["whole"].Success
                && !long.TryParse(mixed.Groups["whole"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out whole))
                return false;

            feet = whole + (num / (double)den);
        }
        else
        {
            if (!DigitFeet.IsMatch(value))
                return false;

            if (!double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out feet))
                return false;
        }

        if (!double.IsFinite(feet) || feet <= 0)
        {
            feet = 0;
            return false;
        }

        return true;
    }

    private static ScalePreset Preset(string family, string label, double feetPerPaperInch)
    {
        return new ScalePreset(family, label, feetPerPaperInch);
    }
}

public sealed class CalibrateDialog : Window
{
    private readonly TextBox _length = new();

    private readonly TextBlock _refusal = new();

    public CalibrateDialog()
    {
        Title = "Calibrate";
        Width = 360;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Content = Body();
        Loaded += (_, _) => _length.Focus();
    }

    public double Feet { get; private set; }

    public static bool TryShow(Window? owner, out double feet)
    {
        feet = 0;
        var dialog = new CalibrateDialog();
        if (owner is not null)
            dialog.Owner = owner;

        if (dialog.ShowDialog() != true)
            return false;

        feet = dialog.Feet;
        return feet > 0 && double.IsFinite(feet);
    }

    private UIElement Body()
    {
        var panel = new StackPanel();
        _length.Margin = new Thickness(12, 12, 12, 4);
        _refusal.Margin = new Thickness(12, 0, 12, 0);
        _refusal.TextWrapping = TextWrapping.Wrap;
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12, 8, 12, 12)
        };
        var ok = new Button
        {
            Content = "OK",
            Width = 80,
            Margin = new Thickness(0, 0, 8, 0),
            IsDefault = true
        };
        ok.Click += AcceptClick;
        var cancel = new Button
        {
            Content = "Cancel",
            Width = 80,
            IsCancel = true
        };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        panel.Children.Add(_length);
        panel.Children.Add(_refusal);
        panel.Children.Add(buttons);
        return panel;
    }

    private void AcceptClick(object sender, RoutedEventArgs e)
    {
        if (!ScalePresets.TryFeet(_length.Text, out var feet))
        {
            _refusal.Text = "Enter digits or a fraction.";
            return;
        }

        Feet = feet;
        DialogResult = true;
    }
}

public partial class SheetView
{
    private readonly Dictionary<string, string> _scaleCaption = new();

    private bool _scaleHooked;

    private Menu? _scaleMenu;

    private bool _calibrating;

    private string _calibratePageId = "";

    private GeometryPoint? _calibrateStart;

    private Line? _calibrateLine;

    public string ScaleCaption(string? pageId)
    {
        if (pageId is not null && _scaleCaption.TryGetValue(pageId, out var caption))
            return caption;

        return "";
    }

    public void ApplyScalePreset(string? pageId, ScalePreset preset)
    {
        if (string.IsNullOrEmpty(pageId))
            pageId = ScalePageId();

        if (string.IsNullOrEmpty(pageId))
            return;

        if (!double.IsFinite(preset.FeetPerPaperInch) || preset.FeetPerPaperInch <= 0)
            return;

        _scaleCaption[pageId] = preset.Caption;
        Scale(pageId, preset.FeetPerPaperInch);
    }

    public Menu ScaleMenu()
    {
        var menu = new Menu
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        };
        var scale = new MenuItem { Header = "Scale" };
        scale.Items.Add(FamilyMenu("Architectural", ScalePresets.Architectural));
        scale.Items.Add(FamilyMenu("Engineer", ScalePresets.Engineer));
        scale.Items.Add(FamilyMenu("Ratio", ScalePresets.Ratio));
        var calibrate = new MenuItem { Header = "Calibrate" };
        calibrate.Click += (_, _) => BeginCalibrate();
        scale.Items.Add(calibrate);
        menu.Items.Add(scale);
        return menu;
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

    // Ortho on locks this segment to the same angles as the rubber band. The origin is the calibrate start.
    public GeometryPoint CalibrateLine(GeometryPoint start, double x, double y)
    {
        if (!OrthoOn || !double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(start.X) || !double.IsFinite(start.Y))
            return new GeometryPoint(x, y);

        var dx = x - start.X;
        var dy = y - start.Y;
        if (dx == 0 && dy == 0)
            return new GeometryPoint(x, y);

        var pointerDegrees = Math.Atan2(dy, dx) * 180 / Math.PI;
        if (pointerDegrees < 0)
            pointerDegrees += 360;

        var steps = new double[4];
        var stepCount = 0;
        steps[stepCount++] = 90;
        if (Angle45)
            steps[stepCount++] = 45;
        if (Angle30)
            steps[stepCount++] = 30;
        if (Angle15)
            steps[stepCount++] = 15;

        var nearestDegrees = 0d;
        var nearestDelta = double.PositiveInfinity;
        for (var i = 0; i < stepCount; i++)
        {
            var candidate = NearestCalibrateAngle(pointerDegrees, steps[i], out var delta);
            if (delta < nearestDelta)
            {
                nearestDelta = delta;
                nearestDegrees = candidate;
            }
        }

        if (nearestDelta > 5)
            return new GeometryPoint(x, y);

        var radians = nearestDegrees * Math.PI / 180;
        var cos = Math.Cos(radians);
        var sin = Math.Sin(radians);
        var along = (dx * cos) + (dy * sin);
        return new GeometryPoint(start.X + (along * cos), start.Y + (along * sin));
    }

    protected override void OnVisualParentChanged(DependencyObject oldParent)
    {
        base.OnVisualParentChanged(oldParent);
        if (_scaleHooked)
            return;

        _scaleHooked = true;
        Loaded += (_, _) => EnsureScaleMenu();
        if (IsLoaded)
            EnsureScaleMenu();
    }

    private void EnsureScaleMenu()
    {
        if (_scaleMenu is not null || Content is not Grid grid)
            return;

        _scaleMenu = ScaleMenu();
        Panel.SetZIndex(_scaleMenu, 2);
        grid.Children.Add(_scaleMenu);
    }

    private MenuItem FamilyMenu(string family, IReadOnlyList<ScalePreset> presets)
    {
        var menu = new MenuItem { Header = family };
        foreach (var preset in presets)
        {
            if (!string.Equals(preset.Family, family, StringComparison.Ordinal))
                continue;

            var item = new MenuItem { Header = preset.Label };
            var chosen = preset;
            item.Click += (_, _) => ApplyScalePreset(null, chosen);
            menu.Items.Add(item);
        }

        return menu;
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

    private GeometryPoint ViewToPage(Point view)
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

    private string ScalePageId()
    {
        if (!string.IsNullOrEmpty(LastPage.ShownPageId))
            return LastPage.ShownPageId;

        return ScalePageIdFromPlace(_openPlace);
    }

    private static string ScalePageIdFromPlace(string? place)
    {
        if (string.IsNullOrEmpty(place))
            return "";

        var split = place.IndexOf('\n');
        if (split <= 0)
            return "";

        return place.Substring(0, split);
    }

    private static double NearestCalibrateAngle(double pointerDegrees, double step, out double delta)
    {
        var candidate = Math.Round(pointerDegrees / step) * step;
        delta = Math.Abs(pointerDegrees - candidate);
        if (delta > 180)
            delta = 360 - delta;

        if (candidate >= 360)
            candidate -= 360;

        return candidate;
    }
}
