using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Workbench.Data;

namespace Workbench.Editor;

public readonly struct PropertyEdit
{
    public string Type { get; init; }

    public string Units { get; init; }

    public int DecimalPlaces { get; init; }

    public int Hidden { get; init; }

    public bool Locked { get; init; }
}

public sealed class EditPropertyDialog : Window
{
    private readonly string _itemId;

    private readonly string _group;

    private readonly string _label;

    private readonly ComboBox _type = new() { IsEditable = false };

    private readonly TextBox _units = new();

    private readonly TextBox _decimalPlaces = new();

    private readonly CheckBox _hidden = new() { Content = "Hidden" };

    private readonly CheckBox _locked = new() { Content = "Locked" };

    private readonly TextBlock _refusal = new();

    private EditPropertyDialog(
        string itemId,
        string group,
        string label,
        string type,
        string units,
        int decimalPlaces,
        int hidden,
        bool locked)
    {
        _itemId = itemId;
        _group = group;
        _label = label;
        Title = "Edit Property";
        Width = 360;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        _type.ItemsSource = AppCatalog.PropertyTypes;
        _type.SelectedItem = AppCatalog.AcceptsType(type) ? type : null;
        _units.Text = units ?? "";
        _decimalPlaces.Text = decimalPlaces.ToString(CultureInfo.InvariantCulture);
        _hidden.IsChecked = hidden != 0;
        _locked.IsChecked = locked;
        Content = Body();
        Loaded += (_, _) => _type.Focus();
    }

    public static bool TryShow(
        Window? owner,
        string itemId,
        string group,
        string label,
        string type,
        string units,
        int decimalPlaces,
        int hidden,
        bool locked,
        out PropertyEdit edited)
    {
        edited = default;
        var targetId = itemId ?? "";
        var targetLabel = label ?? "";
        if (targetId.Length == 0 || targetLabel.Length == 0)
            return false;

        var dialog = new EditPropertyDialog(
            targetId,
            group ?? "",
            targetLabel,
            type ?? "",
            units ?? "",
            decimalPlaces,
            hidden,
            locked);
        if (owner is not null)
            dialog.Owner = owner;

        if (dialog.ShowDialog() != true)
            return false;

        if (!string.Equals(dialog._itemId, targetId, StringComparison.Ordinal)
            || !string.Equals(dialog._group, group ?? "", StringComparison.Ordinal)
            || !string.Equals(dialog._label, targetLabel, StringComparison.Ordinal))
            return false;

        edited = dialog.Edited;
        return AppCatalog.AcceptsType(edited.Type);
    }

    private PropertyEdit Edited { get; set; }

    private UIElement Body()
    {
        var panel = new StackPanel();
        panel.Children.Add(Caption("Type"));
        _type.Margin = new Thickness(12, 0, 12, 4);
        panel.Children.Add(_type);
        panel.Children.Add(Caption("Units"));
        _units.Margin = new Thickness(12, 0, 12, 4);
        panel.Children.Add(_units);
        panel.Children.Add(Caption("DecimalPlaces"));
        _decimalPlaces.Margin = new Thickness(12, 0, 12, 4);
        panel.Children.Add(_decimalPlaces);
        _hidden.Margin = new Thickness(12, 8, 12, 0);
        panel.Children.Add(_hidden);
        _locked.Margin = new Thickness(12, 4, 12, 0);
        panel.Children.Add(_locked);
        _refusal.Margin = new Thickness(12, 8, 12, 0);
        _refusal.TextWrapping = TextWrapping.Wrap;
        panel.Children.Add(_refusal);
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12, 8, 12, 12)
        };
        var save = new Button
        {
            Content = "Save",
            Width = 80,
            Margin = new Thickness(0, 0, 8, 0),
            IsDefault = true
        };
        save.Click += AcceptClick;
        var cancel = new Button
        {
            Content = "Cancel",
            Width = 80,
            IsCancel = true
        };
        buttons.Children.Add(save);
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
        var type = _type.SelectedItem as string;
        if (!AppCatalog.AcceptsType(type)
            || !int.TryParse(_decimalPlaces.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var places))
        {
            _refusal.Text = "The value was not saved.";
            return;
        }

        Edited = new PropertyEdit
        {
            Type = type ?? "",
            Units = _units.Text ?? "",
            DecimalPlaces = places,
            Hidden = _hidden.IsChecked == true ? 1 : 0,
            Locked = _locked.IsChecked == true
        };
        DialogResult = true;
    }
}
