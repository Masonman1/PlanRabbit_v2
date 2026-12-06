using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace Workbench.Editor;

public sealed class PropertyTypeHost : ContentControl
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value),
        typeof(string),
        typeof(PropertyTypeHost),
        new PropertyMetadata("", OnValueChanged));

    public static readonly DependencyProperty EditingProperty = DependencyProperty.Register(
        nameof(Editing),
        typeof(bool),
        typeof(PropertyTypeHost),
        new PropertyMetadata(false));

    private bool _applying;

    private INotifyPropertyChanged? _row;

    private string _kind = "";

    public PropertyTypeHost()
    {
        DataContextChanged += (_, _) => Hook();
        Loaded += (_, _) => Hook();
        Unloaded += (_, _) => Unhook();
    }

    public string Value
    {
        get => (string)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public bool Editing
    {
        get => (bool)GetValue(EditingProperty);
        set => SetValue(EditingProperty, value);
    }

    internal static bool TryRead(DependencyObject root, out string text)
    {
        var host = Find(root);
        if (host is null)
        {
            text = "";
            return false;
        }

        text = host.Current();
        return true;
    }

    internal static bool TryWrite(DependencyObject root, string text)
    {
        var host = Find(root);
        if (host is null)
            return false;

        host.Write(text);
        return true;
    }

    private static void OnValueChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is PropertyTypeHost host && !host.Editing)
            host.Show((string)args.NewValue);
    }

    private static PropertyTypeHost? Find(DependencyObject node)
    {
        if (node is PropertyTypeHost host && host.Editing)
            return host;

        var count = VisualTreeHelper.GetChildrenCount(node);
        for (var i = 0; i < count; i++)
        {
            var found = Find(VisualTreeHelper.GetChild(node, i));
            if (found is not null)
                return found;
        }

        return null;
    }

    private void Hook()
    {
        Unhook();
        _row = DataContext as INotifyPropertyChanged;
        if (_row is not null)
            _row.PropertyChanged += RowChanged;

        Rebuild();
    }

    private void Unhook()
    {
        if (_row is null)
            return;

        _row.PropertyChanged -= RowChanged;
        _row = null;
    }

    private void RowChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(AdvancedTree.AdvancedRow.Type) or nameof(AdvancedTree.AdvancedRow.Name))
            Rebuild();
    }

    private void Rebuild()
    {
        var row = DataContext as AdvancedTree.AdvancedRow;
        var type = row?.Type ?? "";
        var name = row?.Name ?? "";
        if (Content is Control current && string.Equals(_kind, type, StringComparison.Ordinal) && FormFields.Same(current, type))
        {
            if (!Editing)
                Show(Shown(row));

            return;
        }

        _kind = type;
        var control = FormFields.Create(type, name, Shown(row));
        control.ClearValue(WidthProperty);
        control.ClearValue(HeightProperty);
        control.ClearValue(MinHeightProperty);
        control.HorizontalAlignment = HorizontalAlignment.Stretch;
        control.VerticalAlignment = VerticalAlignment.Stretch;
        if (Editing)
            Wire(control, row);
        else
            Freeze(control);

        Content = control;
    }

    private string Shown(AdvancedTree.AdvancedRow? row)
    {
        if (!Editing && !string.IsNullOrEmpty(Value))
            return Value;

        return row?.Formula ?? "";
    }

    private static void Freeze(Control control)
    {
        control.IsHitTestVisible = false;
        if (control is TextBox box)
            box.IsReadOnly = true;
        else if (control is CheckBox check)
            check.IsEnabled = false;
    }

    private void Wire(Control control, AdvancedTree.AdvancedRow? row)
    {
        if (control is TextBox box && row is not null)
        {
            box.SetBinding(TextBox.TextProperty, new Binding(nameof(AdvancedTree.AdvancedRow.Formula))
            {
                Source = row,
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });
            box.Loaded += (_, _) => box.Focus();
            return;
        }

        if (control is CheckBox check && row is not null)
        {
            check.Click += (_, _) =>
            {
                if (_applying)
                    return;

                row.Formula = BoolField.Read(check);
            };
            check.Loaded += (_, _) => check.Focus();
        }
    }

    private void Show(string? value)
    {
        if (Content is not Control control)
            return;

        _applying = true;
        try
        {
            var text = value ?? "";
            if (ColorField.Owns(control))
                ColorField.Paint(control, text);
            else if (control is CheckBox box)
                box.IsChecked = string.Equals(text, "1", StringComparison.Ordinal);
            else if (control is TextBox field && !string.Equals(field.Text, text, StringComparison.Ordinal))
                field.Text = text;
        }
        finally
        {
            _applying = false;
        }
    }

    private string Current()
    {
        return Content is Control control ? FormFields.Read(control) : "";
    }

    private void Write(string text)
    {
        if (DataContext is AdvancedTree.AdvancedRow row)
            row.Formula = text ?? "";

        Show(text);
    }
}
