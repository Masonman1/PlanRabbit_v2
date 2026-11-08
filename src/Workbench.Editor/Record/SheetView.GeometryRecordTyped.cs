using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public sealed class AddLineDialog : Window
{
    private readonly TextBox _distance = new();

    private readonly TextBox _angle = new();

    private readonly TextBlock _refusal = new();

    public AddLineDialog()
    {
        Title = "Add Line";
        Width = 360;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Content = Body();
        Loaded += (_, _) => _distance.Focus();
    }

    public double Distance { get; private set; }

    public double Angle { get; private set; }

    public static bool TryParse(string? distanceText, string? angleText, out double distance, out double angle)
    {
        distance = 0;
        angle = 0;
        return TryNumber(distanceText, out distance) && TryNumber(angleText, out angle);
    }

    public static bool TryShow(Window? owner, out double distance, out double angle)
    {
        distance = 0;
        angle = 0;
        var dialog = new AddLineDialog();
        if (owner is not null)
            dialog.Owner = owner;

        if (dialog.ShowDialog() != true)
            return false;

        distance = dialog.Distance;
        angle = dialog.Angle;
        return double.IsFinite(distance) && double.IsFinite(angle);
    }

    private UIElement Body()
    {
        var panel = new StackPanel();
        panel.Children.Add(Caption("Distance"));
        _distance.Margin = new Thickness(12, 0, 12, 4);
        panel.Children.Add(_distance);
        panel.Children.Add(Caption("Angle"));
        _angle.Margin = new Thickness(12, 0, 12, 4);
        panel.Children.Add(_angle);
        _refusal.Margin = new Thickness(12, 0, 12, 0);
        _refusal.TextWrapping = TextWrapping.Wrap;
        panel.Children.Add(_refusal);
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
        panel.Children.Add(buttons);
        return panel;
    }

    private static TextBlock Caption(string text)
    {
        return new TextBlock
        {
            Text = text,
            Margin = new Thickness(12, 8, 12, 4)
        };
    }

    private void AcceptClick(object sender, RoutedEventArgs e)
    {
        if (!TryParse(_distance.Text, _angle.Text, out var distance, out var angle))
        {
            _refusal.Text = "Enter a distance and an angle.";
            return;
        }

        Distance = distance;
        Angle = angle;
        DialogResult = true;
    }

    private static bool TryNumber(string? text, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            return false;

        return double.IsFinite(value);
    }
}

public partial class SheetView
{
    private bool _recordInputHooked;

    private Window? _typedKeyWindow;

    // Distance is feet on the page scale. Angle is degrees from +X in page space.
    public bool GeometryRecordTyped(double distance, double angleDegrees)
    {
        BindRecordDraft();
        if (_circleClosed || ArmedToolId != LinearToolId || Draft.Points.Count < 1)
            return false;

        if (!double.IsFinite(distance) || !double.IsFinite(angleDegrees))
            return false;

        var pageId = ScalePageId();
        var rate = string.IsNullOrEmpty(pageId) ? 0 : FeetPerPaperInch(pageId);
        if (!double.IsFinite(rate) || rate <= 0)
            return false;

        var pixels = distance / rate * PagePixelsPerPaperInch;
        if (!double.IsFinite(pixels))
            return false;

        var last = Draft.Points[^1];
        var radians = angleDegrees * Math.PI / 180d;
        Draft.Points.Add(new GeometryPoint(
            last.X + (pixels * Math.Cos(radians)),
            last.Y + (pixels * Math.Sin(radians))));
        _pageStroke?.InvalidateVisual();
        return true;
    }

    public void OpenAddLine()
    {
        if (ArmedToolId != LinearToolId)
            return;

        if (!AddLineDialog.TryShow(Window.GetWindow(this), out var distance, out var angle))
            return;

        GeometryRecordTyped(distance, angle);
    }

    protected override void OnContentChanged(object oldContent, object newContent)
    {
        base.OnContentChanged(oldContent, newContent);
        if (_recordInputHooked)
            return;

        _recordInputHooked = true;
        AttachArcInput();
        AttachBoxInput();
        AttachTypedInput();
        AttachFinishInput();
        AttachLastPointInput();
        AttachFreehandInput();
        AttachRecordMove();
    }

    private void AttachTypedInput()
    {
        Loaded += OnTypedLoaded;
        if (IsLoaded)
            OnTypedLoaded(this, new RoutedEventArgs());
    }

    private void OnTypedLoaded(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (window is null || ReferenceEquals(window, _typedKeyWindow))
            return;

        if (_typedKeyWindow is not null)
            _typedKeyWindow.PreviewKeyDown -= OnTypedKey;

        _typedKeyWindow = window;
        _typedKeyWindow.PreviewKeyDown += OnTypedKey;
    }

    private void OnTypedKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.IsRepeat || Keyboard.Modifiers != ModifierKeys.None)
            return;

        if (e.Key != Key.Left && e.Key != Key.Up && e.Key != Key.Right && e.Key != Key.Down)
            return;

        if (ArmedToolId != LinearToolId)
            return;

        e.Handled = true;
        OpenAddLine();
    }
}
