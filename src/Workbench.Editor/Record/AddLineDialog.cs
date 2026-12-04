using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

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
