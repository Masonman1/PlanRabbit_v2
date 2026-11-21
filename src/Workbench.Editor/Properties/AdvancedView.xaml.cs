using System.ComponentModel;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class AdvancedView : UserControl
{
    private readonly List<GridRow> _rows = new();

    private bool _filling;

    private bool _editing;

    private string _editOrigin = "";

    private Point _dragOrigin;

    private GridRow? _dragRow;

    private bool _dragged;

    private readonly Dictionary<string, GridRow> _edited = new(StringComparer.Ordinal);

    private int _session;

    private IReadOnlyList<PropertyKey>? _keys;

    private IReadOnlyDictionary<string, AppCatalog.ScaffoldBag>? _bag;

    private Dictionary<string, PropertyKey>? _known;

    public AdvancedView()
    {
        InitializeComponent();
    }

    public void Reload(IReadOnlyList<PropertyKey> keys, IReadOnlyDictionary<string, AppCatalog.ScaffoldBag> bag)
    {
        if (FormOpener.Session != _session)
        {
            _edited.Clear();
            _session = FormOpener.Session;
        }

        _keys = keys;
        _bag = bag;
        Load(SelectedToken());
    }

    private void AddCategoryClick(object sender, RoutedEventArgs e)
    {
        var typed = (AskText("Add Category") ?? "").Trim();
        if (typed.Length == 0)
            return;

        if (!Catalog(() => new AppCatalog().AddCategory(typed)))
        {
            MessageBox.Show(Window.GetWindow(this), "Enter a category name.", "Add Category");
            return;
        }

        Load("c:" + typed);
    }

    private void AddPropertyClick(object sender, RoutedEventArgs e)
    {
        var category = SelectedCategory();
        if (category is null)
        {
            MessageBox.Show(Window.GetWindow(this), "Select a category.", "Add Property");
            return;
        }

        var typed = (AskText("Add Property") ?? "").Trim();
        if (typed.Length == 0)
            return;

        if (!IsKeyName(typed) || !Catalog(() => new AppCatalog().AddField(category, typed)))
        {
            MessageBox.Show(Window.GetWindow(this), "Enter a name such as MyNumber.", "Add Property");
            return;
        }

        Load("p:" + typed);
    }

    private void PropertySelected(object sender, SelectionChangedEventArgs e)
    {
        ShowSelected();
    }

    private void CellBeginning(object sender, DataGridBeginningEditEventArgs e)
    {
        if (e.Row.Item is not GridRow row)
        {
            e.Cancel = true;
            return;
        }

        var header = e.Column.Header as string;
        if (header == "Name")
        {
            if (!row.CanRename)
            {
                e.Cancel = true;
                return;
            }

            _editing = true;
            _editOrigin = row.Name;
            return;
        }

        if (header is "Input Units" or "Output Units")
        {
            if (row.IsCategory)
            {
                e.Cancel = true;
                return;
            }

            _editing = true;
            return;
        }

        e.Cancel = true;
    }

    private void CellEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        _editing = false;
        if (e.EditAction != DataGridEditAction.Commit || e.Row.Item is not GridRow row)
            return;

        var header = e.Column.Header as string;
        if (header == "Name")
        {
            var next = (row.Name ?? "").Trim();
            if (next.Length == 0 || string.Equals(next, _editOrigin, StringComparison.Ordinal))
            {
                row.Name = _editOrigin;
                return;
            }

            var category = row.IsCategory;
            var saved = category
                ? Catalog(() => new AppCatalog().RenameCategory(_editOrigin, next))
                : Catalog(() => new AppCatalog().RenameField(row.Key, next));
            if (!saved)
            {
                row.Name = _editOrigin;
                MessageBox.Show(Window.GetWindow(this), "That name is already used.", "Advanced");
                return;
            }

            row.Name = next;

            if (category)
                Dispatcher.BeginInvoke(() => Load("c:" + next));
            return;
        }

        if (header is "Input Units" or "Output Units")
            Catalog(() =>
            {
                new AppCatalog().SaveUnits(row.Key, row.InputUnit, row.OutputUnit);
                return true;
            });
    }

    private void RowLoading(object sender, DataGridRowEventArgs e)
    {
        e.Row.FontWeight = e.Row.Item is GridRow row && row.IsCategory
            ? FontWeights.Bold
            : FontWeights.Normal;
    }

    private void GridKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete || _editing)
            return;

        if (PropertyGrid.SelectedItem is not GridRow row)
            return;

        e.Handled = true;
        if (row.IsCategory)
        {
            if (!Catalog(() => new AppCatalog().DeleteCategory(row.Name)))
            {
                MessageBox.Show(Window.GetWindow(this), "This category cannot be deleted.", "Advanced");
                return;
            }

            Load(null);
            return;
        }

        if (!Catalog(() => new AppCatalog().DeleteField(row.Key)))
        {
            MessageBox.Show(Window.GetWindow(this), "This property cannot be deleted.", "Advanced");
            return;
        }

        Load("c:" + row.Category);
    }

    private void FieldChanged(object sender, TextChangedEventArgs e)
    {
        if (_filling || PropertyGrid.SelectedItem is not GridRow row || row.IsCategory)
            return;

        row.Label = LabelBox.Text ?? "";
        row.ValueType = TypeBox.Text ?? "";
        row.Value = ValueBox.Text ?? "";
        row.Source.Label = row.Label;
        row.Source.ValueType = row.ValueType;
        _edited[row.Key] = row;
        StoreValue(row);
    }

    private void FormulaChanged(object sender, TextChangedEventArgs e)
    {
        if (_filling || PropertyGrid.SelectedItem is not GridRow row || row.IsCategory)
            return;

        row.Formula = FormulaBox.Text ?? "";
        StoreFormula(row);
        ShowResult();
    }

    private void PropertyDragDown(object sender, MouseButtonEventArgs e)
    {
        _dragOrigin = e.GetPosition(null);
        _dragRow = RowAt(e.OriginalSource as DependencyObject);
        _dragged = false;
        if (_dragRow is null || _dragRow.IsCategory || IsEditColumn(e.OriginalSource as DependencyObject))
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
        if (e.LeftButton != MouseButtonState.Pressed || _dragRow is null || _dragRow.IsCategory || _dragged)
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
        var allow = PropertyGrid.SelectedItem is GridRow row && !row.IsCategory && e.Data.GetDataPresent(DataFormats.Text);
        e.Effects = allow ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void FormulaDrop(object sender, DragEventArgs e)
    {
        if (PropertyGrid.SelectedItem is not GridRow row || row.IsCategory || !e.Data.GetDataPresent(DataFormats.Text))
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

    private void Load(string? token)
    {
        _rows.Clear();
        CategoryGrid grid;
        try
        {
            grid = new AppCatalog().ReadCategoryGrid();
        }
        catch (Exception error) when (CatalogFault(error))
        {
            grid = new CategoryGrid();
        }

        var formulas = ReadFormulas();
        ReadKnown();
        foreach (var category in grid.Categories)
        {
            if (string.IsNullOrEmpty(category.Name))
                continue;

            _rows.Add(new GridRow
            {
                IsCategory = true,
                Name = category.Name,
                Locked = category.Locked
            });
            foreach (var field in grid.Fields)
            {
                if (!string.Equals(field.Category, category.Name, StringComparison.Ordinal))
                    continue;

                if (string.IsNullOrEmpty(field.Key))
                    continue;

                formulas.TryGetValue(field.Key, out var expression);
                var source = FindKey(field.Key);
                var label = source is null ? field.Name ?? "" : source.Label ?? "";
                var type = source is null ? "" : source.ValueType ?? "";
                source ??= new PropertyKey
                {
                    Key = field.Key,
                    Label = label,
                    ValueType = type
                };
                var row = new GridRow
                {
                    Key = field.Key,
                    Category = category.Name,
                    Name = field.Name ?? "",
                    Label = label,
                    ValueType = type,
                    Value = ValueOf(field.Key),
                    Formula = expression ?? "",
                    InputUnit = field.InputUnit ?? "",
                    OutputUnit = field.OutputUnit ?? "",
                    Result = ResultText(field.Key),
                    Locked = field.Locked,
                    JobLevel = field.JobLevel,
                    Source = source
                };
                if (_edited.TryGetValue(field.Key, out var edited))
                {
                    row.Label = edited.Label ?? "";
                    row.ValueType = edited.ValueType ?? "";
                    row.Value = edited.Value ?? "";
                    row.Source.Label = row.Label;
                    row.Source.ValueType = row.ValueType;
                    if (string.IsNullOrEmpty(row.Source.Unit))
                        row.Source.Unit = edited.Source.Unit ?? "";
                    _edited[field.Key] = row;
                }

                _rows.Add(row);
            }
        }

        ApplyBagFilter();
        GridRow? match = null;
        if (!string.IsNullOrEmpty(token))
        {
            foreach (var row in _rows)
            {
                var rowToken = row.IsCategory ? "c:" + row.Name : "p:" + row.Key;
                if (!string.Equals(rowToken, token, StringComparison.Ordinal))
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
        var row = PropertyGrid.SelectedItem as GridRow;
        var property = row is not null && !row.IsCategory;
        _filling = true;
        LabelBox.IsEnabled = property;
        TypeBox.IsEnabled = property;
        ValueBox.IsEnabled = property;
        FormulaBox.IsEnabled = property;
        LabelBox.Text = property ? row!.Label : "";
        TypeBox.Text = property ? row!.ValueType : "";
        ValueBox.Text = property ? row!.Value : "";
        FormulaBox.Text = property ? row!.Formula : "";
        _filling = false;
        ShowResult();
    }

    private void ShowResult()
    {
        if (PropertyGrid.SelectedItem is not GridRow row || row.IsCategory || !TryEvaluate(FormulaBox.Text, out var result))
        {
            FormulaResult.Text = "";
            return;
        }

        FormulaResult.Text = result.ToString("0.########", CultureInfo.InvariantCulture);
    }

    private string? SelectedToken()
    {
        if (PropertyGrid.SelectedItem is not GridRow row)
            return null;

        return row.IsCategory ? "c:" + row.Name : "p:" + row.Key;
    }

    private string? SelectedCategory()
    {
        if (PropertyGrid.SelectedItem is not GridRow row)
            return null;

        return row.IsCategory ? row.Name : row.Category;
    }

    private static string ResultText(string key)
    {
        if (string.Equals(key, AppCatalog.LinearTotalKey, StringComparison.Ordinal))
            return "0";

        return "";
    }

    private void StoreValue(GridRow row)
    {
        FormOpener.Add(row.Source);
        FormOpener.Put(row.Key, row.Value ?? "");
        if (_bag is IDictionary<string, AppCatalog.ScaffoldBag> writable)
        {
            if (!writable.TryGetValue(row.Key, out var stored) || stored is null)
            {
                stored = new AppCatalog.ScaffoldBag();
                writable[row.Key] = stored;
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

    private void ReadKnown()
    {
        var known = new Dictionary<string, PropertyKey>(StringComparer.Ordinal);
        if (_keys is not null)
        {
            foreach (var key in _keys)
            {
                if (!string.IsNullOrEmpty(key.Key))
                    known[key.Key] = key;
            }
        }

        try
        {
            foreach (var key in new AppCatalog().LoadPropertyKeys())
            {
                if (string.IsNullOrEmpty(key.Key) || known.ContainsKey(key.Key))
                    continue;

                known[key.Key] = key;
            }
        }
        catch (Exception error) when (CatalogFault(error))
        {
        }

        _known = known;
    }

    private PropertyKey? FindKey(string key)
    {
        if (_known is not null && _known.TryGetValue(key, out var found))
            return found;

        return null;
    }

    private string ValueOf(string key)
    {
        if (_bag is not null && _bag.TryGetValue(key, out var stored) && stored is not null)
            return stored.Value ?? "";

        return "";
    }

    private static void StoreFormula(GridRow row)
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

    private static bool Catalog(Func<bool> action)
    {
        try
        {
            return action();
        }
        catch (Exception error) when (CatalogFault(error))
        {
            return false;
        }
    }

    private string? AskText(string title)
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
            Title = title,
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

    private static GridRow? RowAt(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is DataGridRow grid && grid.Item is GridRow row)
                return row;

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    private static bool IsEditColumn(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is DataGridCell cell)
            {
                var header = cell.Column?.Header as string;
                return header is "Name" or "Input Units" or "Output Units";
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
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
            if (row.IsCategory || !string.Equals(row.Key, name, StringComparison.Ordinal))
                continue;

            return TryQuantity(row.Result, out var number) ? number : null;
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

    private sealed class GridRow : INotifyPropertyChanged
    {
        private string _name = "";

        private string _formula = "";

        private string _input = "";

        private string _output = "";

        private string _result = "";

        public event PropertyChangedEventHandler? PropertyChanged;

        public bool IsCategory { get; set; }

        public string Key { get; set; } = "";

        public string Category { get; set; } = "";

        public bool Locked { get; set; }

        public bool JobLevel { get; set; }

        public string Label { get; set; } = "";

        public string ValueType { get; set; } = "";

        public string Value { get; set; } = "";

        public PropertyKey Source { get; set; } = new();

        public bool CanRename => IsCategory ? !Locked : !Locked && !JobLevel;

        public string Name
        {
            get => _name;
            set => Set(ref _name, value);
        }

        public string Formula
        {
            get => _formula;
            set => Set(ref _formula, value);
        }

        public string InputUnit
        {
            get => _input;
            set => Set(ref _input, value);
        }

        public string OutputUnit
        {
            get => _output;
            set => Set(ref _output, value);
        }

        public string Result
        {
            get => _result;
            set => Set(ref _result, value);
        }

        private void Set(ref string field, string value, [CallerMemberName] string? property = null)
        {
            if (field == value)
                return;

            field = value ?? "";
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }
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
