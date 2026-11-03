using System.Windows;
using System.Windows.Controls;

namespace Workbench.Editor;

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
