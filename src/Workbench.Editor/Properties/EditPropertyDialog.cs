using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public readonly struct PropertyEdit
{
    public string Group { get; init; }

    public string Name { get; init; }

    public string Type { get; init; }

    public string Units { get; init; }

    public int DecimalPlaces { get; init; }

    public int Hidden { get; init; }

    public bool Locked { get; init; }
}

public sealed class EditPropertyDialog : Window
{
    private readonly bool _creating;

    private readonly string _group;

    private readonly string _label;

    private readonly IReadOnlyList<string> _groups;

    private readonly TextBox _name = new();

    private readonly ComboBox _groupList = new() { IsEditable = false };

    private readonly ComboBox _type = new() { IsEditable = false };

    private readonly TextBox _units = new();

    private readonly TextBox _decimalPlaces = new();

    private readonly CheckBox _hidden = new() { Content = "Hidden" };

    private readonly CheckBox _locked = new() { Content = "Locked" };

    private readonly TextBlock _refusal = new();

    private EditPropertyDialog(
        bool creating,
        string group,
        string label,
        string type,
        string units,
        int decimalPlaces,
        int hidden,
        bool locked,
        IReadOnlyList<string> groups)
    {
        _creating = creating;
        _group = group;
        _label = label;
        _groups = groups;
        Title = "Edit Property";
        Width = 360;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        _name.Text = "";
        _groupList.ItemsSource = groups;
        _type.ItemsSource = AppCatalog.PropertyTypes;
        _type.SelectedItem = AppCatalog.AcceptsType(type) ? type : null;
        _units.Text = units ?? "";
        _decimalPlaces.Text = creating ? "" : decimalPlaces.ToString(CultureInfo.InvariantCulture);
        _hidden.IsChecked = hidden != 0;
        _locked.IsChecked = locked;
        Content = Body();
        Loaded += (_, _) =>
        {
            if (creating)
                _name.Focus();
            else
                _type.Focus();
        };
    }

    public static bool TryShow(
        Window? owner,
        bool creating,
        string group,
        string label,
        string type,
        string units,
        int decimalPlaces,
        int hidden,
        bool locked,
        IReadOnlyList<string>? groups,
        out PropertyEdit edited)
    {
        edited = default;
        var targetGroup = group ?? "";
        var targetLabel = label ?? "";
        if (!creating && targetLabel.Length == 0)
            return false;

        var allowed = groups ?? Array.Empty<string>();
        var dialog = new EditPropertyDialog(
            creating,
            targetGroup,
            creating ? "" : targetLabel,
            creating ? "" : (type ?? ""),
            creating ? "" : (units ?? ""),
            creating ? 0 : decimalPlaces,
            creating ? 0 : hidden,
            creating ? false : locked,
            allowed);
        if (owner is not null)
            dialog.Owner = owner;

        if (dialog.ShowDialog() != true)
            return false;

        if (!creating
            && (!string.Equals(dialog._group, targetGroup, StringComparison.Ordinal)
                || !string.Equals(dialog._label, targetLabel, StringComparison.Ordinal)))
            return false;

        edited = dialog.Edited;
        return AppCatalog.AcceptsType(edited.Type);
    }

    private PropertyEdit Edited { get; set; }

    private UIElement Body()
    {
        var panel = new StackPanel();
        if (_creating)
        {
            panel.Children.Add(Caption("Name"));
            _name.Margin = new Thickness(12, 0, 12, 4);
            panel.Children.Add(_name);
            if (_groups.Count > 0)
            {
                panel.Children.Add(Caption("Group"));
                _groupList.Margin = new Thickness(12, 0, 12, 4);
                panel.Children.Add(_groupList);
            }
        }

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
        var name = _creating ? (_name.Text ?? "").Trim() : _label;
        var group = _group;
        if (_creating)
        {
            if (name.Length == 0 || GeometryPrimitive.Is(name))
            {
                _refusal.Text = "The value was not saved.";
                return;
            }

            if (_groups.Count > 0)
            {
                group = _groupList.SelectedItem as string ?? "";
                if (!Listed(group))
                {
                    _refusal.Text = "The value was not saved.";
                    return;
                }
            }
        }

        var placesText = _decimalPlaces.Text ?? "";
        if (_creating && string.IsNullOrWhiteSpace(placesText))
            placesText = "0";

        if (!AppCatalog.AcceptsType(type)
            || !int.TryParse(placesText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var places))
        {
            _refusal.Text = "The value was not saved.";
            return;
        }

        Edited = new PropertyEdit
        {
            Group = group ?? "",
            Name = name ?? "",
            Type = type ?? "",
            Units = _units.Text ?? "",
            DecimalPlaces = places,
            Hidden = _hidden.IsChecked == true ? 1 : 0,
            Locked = _locked.IsChecked == true
        };
        DialogResult = true;
    }

    private bool Listed(string group)
    {
        foreach (var name in _groups)
        {
            if (string.Equals(name, group, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
