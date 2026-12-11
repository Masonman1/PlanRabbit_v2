using System.Data.Common;
using System.Globalization;
using System.IO;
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

    public string AdvancedGroup { get; init; }
}

public sealed class EditPropertyDialog : Window
{
    private readonly bool _creating;

    private readonly string _group;

    private readonly string _label;

    private readonly bool _advancedGroups;

    private readonly string _advancedGroup;

    private readonly IReadOnlyList<string> _groups;

    private readonly TextBox _name = new();

    private readonly ComboBox _groupList = new() { IsEditable = false };

    private readonly ComboBox _type = new() { IsEditable = false };

    private readonly TextBox _units = new();

    private readonly TextBox _decimalPlaces = new();

    private readonly CheckBox _hidden = new() { Content = "Hidden" };

    private readonly CheckBox _locked = new() { Content = "Locked" };

    private readonly TextBlock _refusal = new();

    private readonly Action<PropertyEdit>? _saved;

    private readonly bool _warnUnlock;

    private readonly bool _customLock;

    private readonly bool _openedLocked;

    private bool _lockGuard;

    private EditPropertyDialog(
        bool creating,
        string group,
        string label,
        string type,
        string units,
        int decimalPlaces,
        int hidden,
        bool locked,
        IReadOnlyList<string> groups,
        bool advancedGroups,
        string advancedGroup,
        Action<PropertyEdit>? saved,
        bool warnUnlock,
        bool customLock)
    {
        _creating = creating;
        _group = group;
        _label = label;
        _advancedGroups = advancedGroups;
        _advancedGroup = advancedGroup ?? "";
        _groups = groups;
        _saved = saved;
        _warnUnlock = warnUnlock;
        _customLock = customLock;
        _openedLocked = locked;
        Title = "Edit Property";
        Width = 360;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        _name.Text = "";
        _groupList.ItemsSource = groups;
        if (advancedGroups)
            SelectListed(_advancedGroup);
        _type.ItemsSource = AppCatalog.PropertyTypes;
        _type.SelectedItem = AppCatalog.AcceptsType(type) ? type : null;
        _units.Text = units ?? "";
        _decimalPlaces.Text = creating ? "" : decimalPlaces.ToString(CultureInfo.InvariantCulture);
        _hidden.IsChecked = hidden != 0;
        _locked.IsChecked = locked;
        _locked.Checked += LockChanged;
        _locked.Unchecked += LockChanged;
        Content = Body();
        ApplyLockChrome();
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
        out PropertyEdit edited,
        bool advancedGroups = false,
        string advancedGroup = "",
        Action<PropertyEdit>? saved = null,
        bool warnUnlock = false,
        bool customLock = false)
    {
        edited = default;
        var targetGroup = group ?? "";
        var targetLabel = label ?? "";
        if (!creating && targetLabel.Length == 0)
            return false;

        var allowed = groups ?? Array.Empty<string>();
        if (advancedGroups)
        {
            while (true)
            {
                try
                {
                    allowed = GroupNames();
                    break;
                }
                catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
                {
                    if (ExternalFault.Show(owner, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                        continue;

                    return false;
                }
                catch (Exception error) when (PropertyFault.Is(error))
                {
                    return false;
                }
            }
        }

        var dialog = new EditPropertyDialog(
            creating,
            targetGroup,
            creating ? "" : targetLabel,
            creating ? "" : (type ?? ""),
            units ?? "",
            creating ? 0 : decimalPlaces,
            creating ? 0 : hidden,
            creating ? false : locked,
            allowed,
            advancedGroups,
            advancedGroup ?? "",
            saved,
            warnUnlock,
            customLock);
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
            if (!_advancedGroups && _groups.Count > 0)
                AddGroup(panel);
        }

        if (_advancedGroups)
            AddGroup(panel);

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

    private void AddGroup(StackPanel panel)
    {
        panel.Children.Add(Caption("Group"));
        _groupList.Margin = new Thickness(12, 0, 12, 4);
        panel.Children.Add(_groupList);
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
        var advancedGroup = _advancedGroup;
        if (_creating)
        {
            if (name.Length == 0 || GeometryPrimitive.Is(name))
            {
                _refusal.Text = "The value was not saved.";
                return;
            }

            if (!_advancedGroups && _groups.Count > 0)
            {
                group = _groupList.SelectedItem as string ?? "";
                if (!Listed(group))
                {
                    _refusal.Text = "The value was not saved.";
                    return;
                }
            }
        }

        if (_advancedGroups)
        {
            advancedGroup = _groupList.SelectedItem as string ?? "";
            if (!Listed(advancedGroup))
            {
                _refusal.Text = "The value was not saved.";
                return;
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
            Locked = _locked.IsChecked == true,
            AdvancedGroup = advancedGroup ?? ""
        };
        _saved?.Invoke(Edited);
        DialogResult = true;
    }

    private void LockChanged(object sender, RoutedEventArgs e)
    {
        if (_lockGuard)
            return;

        if (_locked.IsChecked != true && _warnUnlock && _openedLocked
            && !PropertyRowCommands.ConfirmDeveloperUnlock(this))
        {
            _lockGuard = true;
            _locked.IsChecked = true;
            _lockGuard = false;
        }

        ApplyLockChrome();
    }

    private void ApplyLockChrome()
    {
        var locked = _locked.IsChecked == true;
        _type.IsEnabled = !locked;
        _units.IsEnabled = !locked;
        _decimalPlaces.IsEnabled = !locked;
        _hidden.IsEnabled = !locked;
        _groupList.IsEnabled = !locked;
        Background = locked
            ? PropertyColumns.LockColor(_customLock)
            : SystemColors.WindowBrush;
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

    private void SelectListed(string name)
    {
        foreach (var group in _groups)
        {
            if (!string.Equals(group, name, StringComparison.Ordinal))
                continue;

            _groupList.SelectedItem = group;
            return;
        }
    }

    private static List<string> GroupNames()
    {
        var records = new AppCatalog().ReadAdvancedGroups();
        var names = new List<string>();
        foreach (var record in records)
            names.Add(record.Name ?? "");

        return names;
    }
}
