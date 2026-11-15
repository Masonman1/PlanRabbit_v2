using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class AdvancedView : UserControl
{
    private readonly List<PropertyRow> _rows = new();

    private readonly Dictionary<string, PropertyRow> _edited = new(StringComparer.Ordinal);

    private IDictionary<string, AppCatalog.ScaffoldBag>? _bag;

    private int _session;

    private bool _filling;

    private Point _dragOrigin;

    private PropertyRow? _dragRow;

    private bool _dragged;

    public AdvancedView()
    {
        InitializeComponent();
    }

    public void Reload(IReadOnlyList<PropertyKey> keys, IReadOnlyDictionary<string, AppCatalog.ScaffoldBag> bag)
    {
        _bag = bag as IDictionary<string, AppCatalog.ScaffoldBag>;
        if (FormOpener.Session != _session)
        {
            _edited.Clear();
            _session = FormOpener.Session;
        }

        var formulas = ReadFormulas();
        var selected = (PropertyGrid.SelectedItem as PropertyRow)?.Key;
        _rows.Clear();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            if (string.IsNullOrEmpty(key.Key) || !seen.Add(key.Key))
                continue;

            bag.TryGetValue(key.Key, out var stored);
            var row = new PropertyRow
            {
                Key = key.Key,
                Label = key.Label ?? "",
                ValueType = key.ValueType ?? "",
                Value = stored?.Value ?? "",
                Formula = formulas.TryGetValue(key.Key, out var expression) ? expression : "",
                Source = key
            };
            if (_edited.TryGetValue(key.Key, out var edited))
            {
                ApplyEdit(row, edited);
                _edited[row.Key] = row;
            }

            _rows.Add(row);
        }

        foreach (var edited in _edited.Values.ToList())
        {
            if (!seen.Add(edited.Key))
                continue;

            _rows.Add(edited);
        }

        Bind(selected);
    }

    private void AddPropertyClick(object sender, RoutedEventArgs e)
    {
        var typed = (AskKeyName() ?? "").Trim();
        if (typed.Length == 0)
            return;

        if (!IsKeyName(typed) || _rows.Any(row => string.Equals(row.Key, typed, StringComparison.Ordinal)))
        {
            MessageBox.Show(Window.GetWindow(this), "Enter a name such as MyNumber.", "Add Property");
            return;
        }

        var key = new PropertyKey
        {
            Key = typed,
            Label = typed,
            ValueType = "number",
            Unit = ""
        };
        var added = new PropertyRow
        {
            Key = typed,
            Label = typed,
            ValueType = "number",
            Value = "",
            Formula = "",
            Source = key
        };
        FormOpener.Add(key);
        if (_bag is not null && !_bag.ContainsKey(typed))
            _bag[typed] = new AppCatalog.ScaffoldBag();

        SaveKey(key);
        SaveInstanceValue(typed, "");
        _rows.Add(added);
        _edited[added.Key] = added;
        Bind(added.Key);
    }

    private void PropertySelected(object sender, SelectionChangedEventArgs e)
    {
        ShowSelected();
    }

    private void FieldChanged(object sender, TextChangedEventArgs e)
    {
        if (_filling || PropertyGrid.SelectedItem is not PropertyRow row)
            return;

        row.Label = LabelBox.Text ?? "";
        row.ValueType = TypeBox.Text ?? "";
        row.Value = ValueBox.Text ?? "";
        row.Source.Label = row.Label;
        row.Source.ValueType = row.ValueType;
        _edited[row.Key] = row;
        StoreValue(row);
        ShowResult();
    }

    private void FormulaChanged(object sender, TextChangedEventArgs e)
    {
        if (_filling || PropertyGrid.SelectedItem is not PropertyRow row)
            return;

        row.Formula = FormulaBox.Text ?? "";
        _edited[row.Key] = row;
        StoreFormula(row);
        ShowResult();
    }

    private void PropertyDragDown(object sender, MouseButtonEventArgs e)
    {
        _dragOrigin = e.GetPosition(null);
        _dragRow = RowAt(e.OriginalSource as DependencyObject);
        _dragged = false;
        if (_dragRow is null)
            return;

        e.Handled = true;
        PropertyGrid.CaptureMouse();
    }

    private void PropertyDragUp(object sender, MouseButtonEventArgs e)
    {
        if (PropertyGrid.IsMouseCaptured)
            PropertyGrid.ReleaseMouseCapture();

        if (_dragRow is not null && !_dragged)
            PropertyGrid.SelectedItem = _dragRow;

        _dragRow = null;
    }

    private void PropertyDragMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragRow is null || _dragged)
            return;

        var point = e.GetPosition(null);
        if (Math.Abs(point.X - _dragOrigin.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(point.Y - _dragOrigin.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        var key = _dragRow.Key;
        _dragged = true;
        if (PropertyGrid.IsMouseCaptured)
            PropertyGrid.ReleaseMouseCapture();

        if (IsKeyName(key))
            DragDrop.DoDragDrop(PropertyGrid, key, DragDropEffects.Copy);
    }

    private void FormulaDragOver(object sender, DragEventArgs e)
    {
        var allow = PropertyGrid.SelectedItem is PropertyRow && e.Data.GetDataPresent(DataFormats.Text);
        e.Effects = allow ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void FormulaDrop(object sender, DragEventArgs e)
    {
        if (PropertyGrid.SelectedItem is not PropertyRow || !e.Data.GetDataPresent(DataFormats.Text))
            return;

        var name = e.Data.GetData(DataFormats.Text) as string ?? "";
        if (!IsKeyName(name))
            return;

        var text = FormulaBox.Text ?? "";
        var index = FormulaBox.GetCharacterIndexFromPoint(e.GetPosition(FormulaBox), true);
        if (index < 0 || index > text.Length)
            index = text.Length;

        FormulaBox.Focus();
        FormulaBox.Text = text.Insert(index, name);
        FormulaBox.CaretIndex = index + name.Length;
        e.Handled = true;
    }

    private void FormBuilderClick(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow window)
            window.ShowFormBuilder();
    }

    private void Bind(string? selected)
    {
        PropertyRow? match = null;
        if (!string.IsNullOrEmpty(selected))
        {
            foreach (var row in _rows)
            {
                if (!string.Equals(row.Key, selected, StringComparison.Ordinal))
                    continue;

                match = row;
                break;
            }
        }

        PropertyGrid.ItemsSource = null;
        PropertyGrid.ItemsSource = _rows;
        PropertyGrid.SelectedItem = match;
        ShowSelected();
    }

    private void ShowSelected()
    {
        var row = PropertyGrid.SelectedItem as PropertyRow;
        _filling = true;
        var enabled = row is not null;
        LabelBox.IsEnabled = enabled;
        TypeBox.IsEnabled = enabled;
        ValueBox.IsEnabled = enabled;
        FormulaBox.IsEnabled = enabled;
        LabelBox.Text = row?.Label ?? "";
        TypeBox.Text = row?.ValueType ?? "";
        ValueBox.Text = row?.Value ?? "";
        FormulaBox.Text = row?.Formula ?? "";
        _filling = false;
        ShowResult();
    }

    private void ShowResult()
    {
        if (PropertyGrid.SelectedItem is not PropertyRow || !TryEvaluate(FormulaBox.Text, out var result))
        {
            FormulaResult.Text = "";
            return;
        }

        FormulaResult.Text = result.ToString("0.########", CultureInfo.InvariantCulture);
    }

    private void StoreValue(PropertyRow row)
    {
        FormOpener.Put(row.Key, row.Value ?? "");
        if (_bag is not null)
        {
            if (!_bag.TryGetValue(row.Key, out var stored))
            {
                stored = new AppCatalog.ScaffoldBag();
                _bag[row.Key] = stored;
            }

            stored.Value = row.Value ?? "";
        }

        SaveKey(row.Source);
        if (!FormOpener.HasBag)
            SaveBagValue(row.Key, row.Value ?? "");

        SaveInstanceValue(row.Key, row.Value ?? "");
    }

    private static void SaveInstanceValue(string key, string value)
    {
        var instance = FormOpener.Instance;
        if (instance is null || instance.Id.Length == 0 || string.IsNullOrEmpty(key))
            return;

        if (string.Equals(key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal))
            return;

        instance.Bag.Values[key] = value ?? "";
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return;

        try
        {
            var path = Path.Combine(JobStore.OpenFolder, "project.sqlite");
            new GeometryStore(path).WriteInstance(instance);
        }
        catch (Exception error) when (CatalogFault(error))
        {
        }
    }

    private static void SaveKey(PropertyKey key)
    {
        try
        {
            new AppCatalog().SaveKey(key);
        }
        catch (Exception error) when (CatalogFault(error))
        {
        }
    }

    private static void SaveBagValue(string key, string value)
    {
        try
        {
            new AppCatalog().WriteScaffoldValue(key, value);
        }
        catch (Exception error) when (CatalogFault(error))
        {
        }
    }

    private static void StoreFormula(PropertyRow row)
    {
        try
        {
            new AppCatalog().SaveDefinition(new Definition
            {
                Key = row.Key,
                Kind = "all",
                Expression = row.Formula ?? ""
            });
        }
        catch (Exception error) when (CatalogFault(error))
        {
        }
    }

    private static Dictionary<string, string> ReadFormulas()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            foreach (var definition in new AppCatalog().LoadDefinitions())
            {
                if (!string.Equals(definition.Kind, "all", StringComparison.Ordinal))
                    continue;

                map[definition.Key] = definition.Expression ?? "";
            }
        }
        catch (Exception error) when (CatalogFault(error))
        {
        }

        return map;
    }

    private static void ApplyEdit(PropertyRow row, PropertyRow edited)
    {
        row.Label = edited.Label;
        row.ValueType = edited.ValueType;
        row.Value = edited.Value;
        row.Formula = edited.Formula;
        row.Source.Label = row.Label;
        row.Source.ValueType = row.ValueType;
    }

    private string? AskKeyName()
    {
        var input = new TextBox { Margin = new Thickness(8) };
        var ok = new Button
        {
            Content = "OK",
            Width = 80,
            Margin = new Thickness(0, 0, 8, 0),
            IsDefault = true
        };
        var cancel = new Button { Content = "Cancel", Width = 80, IsCancel = true };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(8)
        };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var panel = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        panel.Children.Add(buttons);
        panel.Children.Add(input);
        var owner = Window.GetWindow(this);
        var dialog = new Window
        {
            Title = "Add Property",
            Content = panel,
            Width = 320,
            Height = 140,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = owner is null
                ? WindowStartupLocation.CenterScreen
                : WindowStartupLocation.CenterOwner,
            Owner = owner,
            ShowInTaskbar = false
        };
        ok.Click += (_, _) => dialog.DialogResult = true;
        input.Loaded += (_, _) => input.Focus();
        if (dialog.ShowDialog() != true)
            return null;

        return input.Text;
    }

    private static PropertyRow? RowAt(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is DataGridRow grid && grid.Item is PropertyRow row)
                return row;

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    private static bool CatalogFault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
    }

    private bool TryEvaluate(string? formula, out double result)
    {
        var reader = new FormulaReader(formula ?? "", Lookup);
        if (!reader.TryExpression(out result) || !reader.Finished)
        {
            result = 0;
            return false;
        }

        if (double.IsNaN(result) || double.IsInfinity(result))
        {
            result = 0;
            return false;
        }

        return true;
    }

    private double? Lookup(string name)
    {
        foreach (var row in _rows)
        {
            if (!string.Equals(row.Key, name, StringComparison.Ordinal))
                continue;

            return TryQuantity(row.Value, out var number) ? number : null;
        }

        return null;
    }

    private static bool TryQuantity(string? text, out double value)
    {
        var source = (text ?? "").Trim();
        if (source.Length == 0)
        {
            value = 0;
            return true;
        }

        if (double.TryParse(source, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            return true;

        var end = 0;
        if (source[0] == '+' || source[0] == '-')
            end = 1;

        var digits = false;
        var dot = false;
        for (; end < source.Length; end++)
        {
            if (char.IsDigit(source[end]))
            {
                digits = true;
                continue;
            }

            if (source[end] == '.' && !dot)
            {
                dot = true;
                continue;
            }

            break;
        }

        if (!digits)
        {
            value = 0;
            return false;
        }

        return double.TryParse(
            source[..end],
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out value);
    }

    private static bool IsKeyName(string name)
    {
        if (name.Length == 0 || !IsKeyStart(name[0]))
            return false;

        for (var index = 1; index < name.Length; index++)
        {
            if (!IsKeyStart(name[index]) && !char.IsDigit(name[index]))
                return false;
        }

        return true;
    }

    private static bool IsKeyStart(char letter)
    {
        return letter == '_' || char.IsLetter(letter);
    }

    private sealed class PropertyRow
    {
        public string Key { get; set; } = "";

        public string Label { get; set; } = "";

        public string ValueType { get; set; } = "";

        public string Value { get; set; } = "";

        public string Formula { get; set; } = "";

        public PropertyKey Source { get; set; } = new();
    }

    private sealed class FormulaReader
    {
        private readonly string _text;

        private readonly Func<string, double?> _lookup;

        private int _index;

        public FormulaReader(string text, Func<string, double?> lookup)
        {
            _text = text;
            _lookup = lookup;
        }

        public bool Finished
        {
            get
            {
                Skip();
                return _index >= _text.Length;
            }
        }

        public bool TryExpression(out double value)
        {
            if (!TryTerm(out value))
                return false;

            while (true)
            {
                Skip();
                var op = Peek();
                if (op != '+' && op != '-')
                    return true;

                _index++;
                if (!TryTerm(out var right))
                    return false;

                value = op == '+' ? value + right : value - right;
            }
        }

        private bool TryTerm(out double value)
        {
            if (!TryUnary(out value))
                return false;

            while (true)
            {
                Skip();
                var op = Peek();
                if (op != '*' && op != '/')
                    return true;

                _index++;
                if (!TryUnary(out var right))
                    return false;

                if (op == '*')
                {
                    value *= right;
                    continue;
                }

                if (right == 0)
                    return false;

                value /= right;
            }
        }

        private bool TryUnary(out double value)
        {
            Skip();
            if (Peek() != '-')
                return TryPrimary(out value);

            _index++;
            if (!TryUnary(out value))
                return false;

            value = -value;
            return true;
        }

        private bool TryPrimary(out double value)
        {
            Skip();
            value = 0;
            var current = Peek();
            if (current == '(')
            {
                _index++;
                if (!TryExpression(out value))
                    return false;

                Skip();
                if (Peek() != ')')
                    return false;

                _index++;
                return true;
            }

            if (IsNumberStart(current))
                return TryNumber(out value);

            if (IsKeyStart(current))
                return TryName(out value);

            return false;
        }

        private bool TryNumber(out double value)
        {
            var start = _index;
            var dot = false;
            while (_index < _text.Length)
            {
                var current = _text[_index];
                if (char.IsDigit(current))
                {
                    _index++;
                    continue;
                }

                if (current == '.' && !dot)
                {
                    dot = true;
                    _index++;
                    continue;
                }

                break;
            }

            return double.TryParse(
                _text[start.._index],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out value);
        }

        private bool TryName(out double value)
        {
            var start = _index;
            _index++;
            while (_index < _text.Length && (IsKeyStart(_text[_index]) || char.IsDigit(_text[_index])))
                _index++;

            var found = _lookup(_text[start.._index]);
            if (found is null)
            {
                value = 0;
                return false;
            }

            value = found.Value;
            return true;
        }

        private bool IsNumberStart(char current)
        {
            if (char.IsDigit(current))
                return true;

            return current == '.'
                && _index + 1 < _text.Length
                && char.IsDigit(_text[_index + 1]);
        }

        private void Skip()
        {
            while (_index < _text.Length && char.IsWhiteSpace(_text[_index]))
                _index++;
        }

        private char Peek()
        {
            return _index < _text.Length ? _text[_index] : '\0';
        }
    }
}
