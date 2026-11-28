using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.Grid.Helpers;
using Workbench.Data;

namespace Workbench.Editor;

public partial class DeveloperView : UserControl
{
    private DeveloperRow? _row;

    private string _column = "";

    private string? _typed;

    private string _origin = "";

    private string _keyGroup = "";

    private string _keyName = "";

    public DeveloperView()
    {
        InitializeComponent();
        DeveloperGrid.CurrentCellValidating += CellValidating;
    }

    private void Shown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
            LoadRows();
    }

    private void LoadRows()
    {
        var rows = new ObservableCollection<DeveloperRow>();
        foreach (var record in new AppCatalog().ReadDefaultProperties())
        {
            var row = new DeveloperRow();
            ApplyStored(row, record);
            rows.Add(row);
        }

        ApplyComputed(rows, false);
        DeveloperGrid.ItemsSource = rows;
    }

    private void CellBegin(object sender, CurrentCellBeginEditEventArgs e)
    {
        _row = DeveloperGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as DeveloperRow;
        _column = e.Column?.MappingName ?? "";
        _typed = null;
        _origin = "";
        _keyGroup = "";
        _keyName = "";
        if (_row is null || _column == "Result" || Primitive(_row.Name))
        {
            e.Cancel = true;
            _row = null;
            _column = "";
            return;
        }

        _origin = ValueOf(_row, _column);
        _keyGroup = _row.Group ?? "";
        _keyName = _row.Name ?? "";
    }

    private void CellValidating(object? sender, CurrentCellValidatingEventArgs e)
    {
        _typed = e.NewValue?.ToString() ?? "";
        if (_column.Length == 0)
            _column = e.Column?.MappingName ?? "";
    }

    private void CellEnd(object sender, CurrentCellEndEditEventArgs e)
    {
        var row = _row ?? DeveloperGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as DeveloperRow;
        var column = _column;
        var text = _typed ?? (row is null ? null : ValueOf(row, column));
        var origin = _origin;
        var keyGroup = _keyGroup;
        var keyName = _keyName;
        var rowIndex = e.RowColumnIndex.RowIndex;
        _row = null;
        _column = "";
        _typed = null;
        _origin = "";
        _keyGroup = "";
        _keyName = "";
        if (row is null || text is null || StoredColumn(column).Length == 0)
            return;

        if (column == "Name" || column == "Lock" || column == "Lightbulb")
            text = text.Trim();

        if (string.Equals(text, origin, StringComparison.Ordinal))
        {
            Assign(row, column, origin);
            DeveloperGrid.UpdateDataRow(rowIndex);
            return;
        }

        if (keyGroup.Length == 0 || keyName.Length == 0 || Primitive(keyName))
        {
            Restore(row, column, origin, rowIndex, "The value was not saved.");
            return;
        }

        if (!TryFill(column, text, keyGroup, keyName, out var record))
        {
            Restore(row, column, origin, rowIndex, "The value was not saved.");
            return;
        }

        var catalog = new AppCatalog();
        int written;
        try
        {
            var previous = column == "Name" ? keyName : column == "Group" ? keyGroup : null;
            written = catalog.WriteDefaultProperty(record, StoredColumn(column), previous);
        }
        catch (Exception error)
        {
            var message = string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
            Restore(row, column, origin, rowIndex, message);
            return;
        }

        if (written == 0)
        {
            Restore(row, column, origin, rowIndex, "The value was not saved.");
            return;
        }

        var stored = catalog.ReadDefaultProperty(record.Group, record.Label);
        if (stored is null)
            return;

        if (column == "Group")
        {
            LoadRows();
            return;
        }

        ApplyStored(row, stored);
        if (column == "Formula" && DeveloperGrid.ItemsSource is ObservableCollection<DeveloperRow> formulaRows)
            ApplyComputed(formulaRows, true);

        DeveloperGrid.UpdateDataRow(rowIndex);
    }

    private void ApplyComputed(ObservableCollection<DeveloperRow> rows, bool refresh)
    {
        var items = new List<(string? Name, string? Formula)>(rows.Count);
        foreach (var item in rows)
            items.Add((item.Name, item.Formula));

        var results = FormulaMath.Results(items);
        foreach (var item in rows)
        {
            var name = item.Name ?? "";
            item.Result = results.TryGetValue(name, out var text) ? text : "";
            if (refresh)
                RefreshRow(item);
        }
    }

    private void RefreshRow(DeveloperRow row)
    {
        var index = DeveloperGrid.ResolveToRowIndex(row);
        if (index >= 0)
            DeveloperGrid.UpdateDataRow(index);
    }

    private void Restore(DeveloperRow row, string column, string origin, int rowIndex, string message)
    {
        Assign(row, column, origin);
        DeveloperGrid.UpdateDataRow(rowIndex);
        var owner = Window.GetWindow(this);
        if (owner is null)
            MessageBox.Show(message, "Developer", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            MessageBox.Show(owner, message, "Developer", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private static void ApplyStored(DeveloperRow row, PropertyRecord stored)
    {
        row.Group = stored.Group ?? "";
        row.Name = stored.Label ?? "";
        row.Formula = stored.Formula ?? "";
        row.InputUnits = stored.InputUnits ?? "";
        row.OutputUnits = stored.Units ?? "";
        row.Lock = stored.Locked ? "True" : "False";
        row.Lightbulb = stored.Input.ToString(CultureInfo.InvariantCulture);
        row.AdvancedGroup = stored.AdvancedGroup ?? "";
    }

    private static bool TryFill(
        string column,
        string text,
        string keyGroup,
        string keyName,
        out PropertyRecord record)
    {
        record = new PropertyRecord
        {
            Group = keyGroup,
            Label = keyName
        };
        switch (column)
        {
            case "Name":
                var label = text.Trim();
                if (label.Length == 0)
                    return false;

                record.Label = label;
                return true;
            case "Group":
                record.Group = text;
                return true;
            case "Formula":
                record.Formula = text;
                return true;
            case "InputUnits":
                record.InputUnits = text;
                return true;
            case "OutputUnits":
                record.Units = text;
                return true;
            case "Lock":
                if (string.Equals(text, "True", StringComparison.OrdinalIgnoreCase))
                {
                    record.Locked = true;
                    return true;
                }

                if (string.Equals(text, "False", StringComparison.OrdinalIgnoreCase))
                {
                    record.Locked = false;
                    return true;
                }

                return false;
            case "Lightbulb":
                if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var input))
                    return false;

                record.Input = input;
                return true;
            case "AdvancedGroup":
                record.AdvancedGroup = text;
                return true;
            default:
                return false;
        }
    }

    private static string StoredColumn(string column)
    {
        switch (column)
        {
            case "Name":
                return "Label";
            case "Formula":
                return "Formula";
            case "InputUnits":
                return "InputUnits";
            case "OutputUnits":
                return "Units";
            case "Lock":
                return "Locked";
            case "Lightbulb":
                return "Input";
            case "AdvancedGroup":
                return "AdvancedGroup";
            case "Group":
                return "Group";
            default:
                return "";
        }
    }

    private static string ValueOf(DeveloperRow row, string column)
    {
        switch (column)
        {
            case "Group":
                return row.Group ?? "";
            case "Name":
                return row.Name ?? "";
            case "Formula":
                return row.Formula ?? "";
            case "InputUnits":
                return row.InputUnits ?? "";
            case "OutputUnits":
                return row.OutputUnits ?? "";
            case "Lock":
                return row.Lock ?? "";
            case "Lightbulb":
                return row.Lightbulb ?? "";
            case "AdvancedGroup":
                return row.AdvancedGroup ?? "";
            default:
                return "";
        }
    }

    private static void Assign(DeveloperRow row, string column, string value)
    {
        switch (column)
        {
            case "Group":
                row.Group = value;
                break;
            case "Name":
                row.Name = value;
                break;
            case "Formula":
                row.Formula = value;
                break;
            case "InputUnits":
                row.InputUnits = value;
                break;
            case "OutputUnits":
                row.OutputUnits = value;
                break;
            case "Lock":
                row.Lock = value;
                break;
            case "Lightbulb":
                row.Lightbulb = value;
                break;
            case "AdvancedGroup":
                row.AdvancedGroup = value;
                break;
        }
    }

    private static bool Primitive(string name)
    {
        return string.Equals(name, "!LinearTotal", StringComparison.Ordinal)
            || string.Equals(name, "!PointCount", StringComparison.Ordinal)
            || string.Equals(name, "!SegmentCount", StringComparison.Ordinal);
    }

    private void AddLayerPropertyClick(object sender, RoutedEventArgs e)
    {
    }

    private void DeleteLayerPropertyClick(object sender, RoutedEventArgs e)
    {
    }

    private void ImportLayerPropertiesClick(object sender, RoutedEventArgs e)
    {
    }

    private sealed class DeveloperRow
    {
        public string Group { get; set; } = "";

        public string Name { get; set; } = "";

        public string Formula { get; set; } = "";

        public string InputUnits { get; set; } = "";

        public string Result { get; set; } = "";

        public string OutputUnits { get; set; } = "";

        public string Lock { get; set; } = "";

        public string Lightbulb { get; set; } = "";

        public string AdvancedGroup { get; set; } = "";
    }
}

internal static class FormulaMath
{
    private readonly struct Scope
    {
        internal string? Label { get; init; }

        internal IReadOnlyDictionary<string, double>? Parent { get; init; }

        internal IReadOnlyList<IReadOnlyDictionary<string, double>>? Children { get; init; }

        internal double? Scale { get; init; }

        internal IReadOnlyDictionary<string, double>? Prices { get; init; }

        internal IReadOnlyDictionary<string, double>? Named { get; init; }
    }

    internal static bool TryEvaluate(string? formula, Func<string, double?> lookup, out double result)
    {
        return TryEvaluate(formula, lookup, default, out result);
    }

    internal static Dictionary<string, string> Results(IReadOnlyList<(string? Name, string? Formula)> rows)
    {
        var results = new Dictionary<string, string>(StringComparer.Ordinal);
        var entered = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in rows)
        {
            var name = item.Name ?? "";
            if (name.Length == 0 || results.ContainsKey(name))
                continue;

            if (IsSystemPrimitive(name))
            {
                results[name] = Format(InstancePrimitives.Value(name));
                continue;
            }

            results[name] = TryEvaluate(item.Formula, key => Lookup(key, rows, entered), out var value)
                ? Format(value)
                : "";
        }

        return results;
    }

    private static double? Lookup(
        string name,
        IReadOnlyList<(string? Name, string? Formula)> rows,
        HashSet<string> entered)
    {
        var wanted = (name ?? "").Trim();
        if (wanted.Length == 0)
            return null;

        if (wanted.StartsWith("!", StringComparison.Ordinal))
            return InstancePrimitives.Value(wanted);

        string? formula = null;
        var found = false;
        foreach (var item in rows)
        {
            if (!string.Equals((item.Name ?? "").Trim(), wanted, StringComparison.Ordinal))
                continue;

            formula = item.Formula;
            found = true;
            break;
        }

        if (!found)
            return null;

        if (string.IsNullOrEmpty(formula))
            return 0;

        if (!entered.Add(wanted))
            return 0;

        try
        {
            TryEvaluate(formula, key => Lookup(key, rows, entered), out var result);
            return result;
        }
        finally
        {
            entered.Remove(wanted);
        }
    }

    private static string Format(double value)
    {
        return value.ToString("0.########", CultureInfo.InvariantCulture);
    }

    private static bool IsSystemPrimitive(string name)
    {
        return string.Equals(name, "!LinearTotal", StringComparison.Ordinal)
            || string.Equals(name, "!PointCount", StringComparison.Ordinal)
            || string.Equals(name, "!SegmentCount", StringComparison.Ordinal);
    }

    private static bool TryEvaluate(
        string? formula,
        Func<string, double?> lookup,
        Scope scope,
        out double result)
    {
        var reader = new Reader(formula ?? "", lookup, scope);
        if (!reader.TryParse(out var evaluate) || reader.Broken || !reader.AtEnd)
        {
            result = 0;
            return false;
        }

        result = evaluate();
        if (reader.Failed || double.IsNaN(result) || double.IsInfinity(result))
        {
            result = 0;
            return false;
        }

        return true;
    }

    private sealed class Reader
    {
        private readonly string _text;

        private readonly Func<string, double?> _lookup;

        private readonly Scope _scope;

        private int _index;

        public Reader(string text, Func<string, double?> lookup, Scope scope)
        {
            _text = text;
            _lookup = lookup;
            _scope = scope;
        }

        public bool Failed { get; private set; }

        public bool Broken { get; private set; }

        public bool AtEnd
        {
            get
            {
                Skip();
                return _index >= _text.Length;
            }
        }

        public bool TryParse(out Func<double> evaluate)
        {
            return TryOr(out evaluate);
        }

        private bool TryOr(out Func<double> evaluate)
        {
            if (!TryAnd(out evaluate))
                return false;

            while (Match("OR"))
            {
                if (!TryAnd(out var right))
                    return false;

                var left = evaluate;
                evaluate = () =>
                {
                    if (left() != 0)
                        return 1;

                    return right() != 0 ? 1 : 0;
                };
            }

            return true;
        }

        private bool TryAnd(out Func<double> evaluate)
        {
            if (!TryNot(out evaluate))
                return false;

            while (Match("AND"))
            {
                if (!TryNot(out var right))
                    return false;

                var left = evaluate;
                evaluate = () =>
                {
                    if (left() == 0)
                        return 0;

                    return right() == 0 ? 0 : 1;
                };
            }

            return true;
        }

        private bool TryNot(out Func<double> evaluate)
        {
            if (!Match("NOT"))
                return TryCompare(out evaluate);

            if (!TryNot(out var inner))
            {
                evaluate = Zero;
                return false;
            }

            evaluate = () => inner() == 0 ? 1 : 0;
            return true;
        }

        private bool TryCompare(out Func<double> evaluate)
        {
            if (!TrySum(out evaluate))
                return false;

            while (TryCompareOp(out var op))
            {
                if (!TrySum(out var right))
                    return false;

                var left = evaluate;
                var compare = op;
                evaluate = () => compare switch
                {
                    "=" => left() == right() ? 1 : 0,
                    "<>" => left() != right() ? 1 : 0,
                    ">" => left() > right() ? 1 : 0,
                    "<" => left() < right() ? 1 : 0,
                    ">=" => left() >= right() ? 1 : 0,
                    _ => left() <= right() ? 1 : 0
                };
            }

            return true;
        }

        private bool TrySum(out Func<double> evaluate)
        {
            if (!TryProduct(out evaluate))
                return false;

            while (true)
            {
                Skip();
                var op = Peek();
                if (op != '+' && op != '-')
                    return true;

                _index++;
                if (!TryProduct(out var right))
                    return false;

                var left = evaluate;
                var sign = op;
                evaluate = () =>
                {
                    var amount = right();
                    return sign == '+' ? left() + amount : left() - amount;
                };
            }
        }

        private bool TryProduct(out Func<double> evaluate)
        {
            if (!TryUnary(out evaluate))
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

                var left = evaluate;
                var sign = op;
                evaluate = () =>
                {
                    var amount = right();
                    if (sign == '*')
                        return left() * amount;

                    if (amount == 0)
                    {
                        Failed = true;
                        return 0;
                    }

                    return left() / amount;
                };
            }
        }

        private bool TryUnary(out Func<double> evaluate)
        {
            Skip();
            var op = Peek();
            if (op != '+' && op != '-')
                return TryPrimary(out evaluate);

            _index++;
            if (!TryUnary(out var inner))
            {
                evaluate = Zero;
                return false;
            }

            if (op == '+')
            {
                evaluate = inner;
                return true;
            }

            evaluate = () => -inner();
            return true;
        }

        private bool TryPrimary(out Func<double> evaluate)
        {
            Skip();
            evaluate = Zero;
            if (Match("if"))
                return TryIf(out evaluate);

            if (Peek() == '(')
                return TryGroup(out evaluate);

            if (IsNumberStart(Peek()))
                return TryNumber(out evaluate);

            if (TryFunction(out evaluate))
                return true;

            if (TryParentSame(out evaluate))
                return true;

            if (TryBang(out evaluate))
                return true;

            if (TryPrimitive(out evaluate))
                return true;

            return TryProperty(out evaluate);
        }

        private bool TryIf(out Func<double> evaluate)
        {
            if (!TryOr(out var condition))
            {
                evaluate = Zero;
                return false;
            }

            if (!Match("then"))
            {
                evaluate = Zero;
                return false;
            }

            if (!TryOr(out var whenTrue))
            {
                evaluate = Zero;
                return false;
            }

            var branches = new List<(Func<double> Condition, Func<double> Value)>();
            while (Match("elseif"))
            {
                if (!TryOr(out var nextCondition) || !Match("then") || !TryOr(out var nextValue))
                {
                    evaluate = Zero;
                    return false;
                }

                branches.Add((nextCondition, nextValue));
            }

            Func<double>? otherwise = null;
            if (Match("else"))
            {
                if (!TryOr(out otherwise))
                {
                    evaluate = Zero;
                    return false;
                }
            }

            evaluate = () =>
            {
                if (condition() != 0)
                    return whenTrue();

                foreach (var branch in branches)
                {
                    if (branch.Condition() != 0)
                        return branch.Value();
                }

                return otherwise is null ? 0 : otherwise();
            };
            return true;
        }

        private bool TryGroup(out Func<double> evaluate)
        {
            _index++;
            if (!TryOr(out evaluate))
                return false;

            Skip();
            if (Peek() != ')')
                return false;

            _index++;
            return true;
        }

        private bool TryNumber(out Func<double> evaluate)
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

            if (!double.TryParse(
                    _text[start.._index],
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var number))
            {
                evaluate = Zero;
                return false;
            }

            evaluate = () => number;
            return true;
        }

        private bool TryFunction(out Func<double> evaluate)
        {
            evaluate = Zero;
            var name = FunctionName();
            if (name.Length == 0)
                return false;

            if (!Take('(') || !TryOr(out var argument) || !Take(')'))
            {
                Broken = true;
                return false;
            }

            evaluate = () => ApplyFunction(name, argument());
            return true;
        }

        private string FunctionName()
        {
            Skip();
            if (AtWord("RoundUp"))
                return TakeFunction("RoundUp");

            if (AtWord("RoundDown"))
                return TakeFunction("RoundDown");

            if (AtWord("Round"))
                return TakeFunction("Round");

            if (AtWord("Abs"))
                return TakeFunction("Abs");

            return "";
        }

        private string TakeFunction(string name)
        {
            var after = _index + name.Length;
            Skip();
            var mark = _index;
            _index = after;
            Skip();
            if (Peek() != '(')
            {
                _index = mark;
                return "";
            }

            return name;
        }

        private static double ApplyFunction(string name, double value)
        {
            if (name == "Abs")
                return Math.Abs(value);

            if (name == "Round")
                return Math.Round(value, MidpointRounding.AwayFromZero);

            if (name == "RoundUp")
                return Math.Ceiling(value);

            if (name == "RoundDown")
                return Math.Floor(value);

            return Math.Truncate(value);
        }

        private bool TryParentSame(out Func<double> evaluate)
        {
            evaluate = Zero;
            Skip();
            if (Peek() != '[')
                return false;

            var mark = _index;
            _index++;
            Skip();
            if (Peek() != '.' || _index + 1 >= _text.Length || _text[_index + 1] != '.')
            {
                _index = mark;
                return false;
            }

            _index += 2;
            Skip();
            if (Peek() != ']')
            {
                _index = mark;
                return false;
            }

            _index++;
            evaluate = () => ParentValue(_scope.Label);
            return true;
        }

        private bool TryBang(out Func<double> evaluate)
        {
            evaluate = Zero;
            if (Peek() != '!')
                return false;

            var mark = _index;
            _index++;
            if (!TakeIdent(out var word))
            {
                _index = mark;
                return false;
            }

            if (word == "COUNT")
            {
                if (PeekSkip('(') && !TakeEmptyCall())
                {
                    Broken = true;
                    return false;
                }

                evaluate = () => _scope.Children is null ? 0 : _scope.Children.Count;
                return true;
            }

            if (word is "SUM" or "MIN" or "MAX" or "PARENT")
            {
                if (!PeekSkip('('))
                {
                    _index = mark;
                    return false;
                }

                if (!Take('(') || !TakeLabel(out var label) || !Take(')'))
                {
                    Broken = true;
                    return false;
                }

                evaluate = word switch
                {
                    "SUM" => () => Sum(label),
                    "MIN" => () => Extreme(label, smallest: true),
                    "MAX" => () => Extreme(label, smallest: false),
                    _ => () => ParentValue(label)
                };
                return true;
            }

            _index = mark;
            return false;
        }

        private bool TakeEmptyCall()
        {
            if (!Take('('))
                return false;

            Skip();
            if (Peek() != ')')
                return false;

            _index++;
            return true;
        }

        private bool TryPrimitive(out Func<double> evaluate)
        {
            evaluate = Zero;
            if (Peek() != '_')
                return false;

            var mark = _index;
            if (!TakeIdent(out var token))
            {
                _index = mark;
                return false;
            }

            if (token == "_Price" && PeekSkip('('))
            {
                if (!Take('(') || !TakeLabel(out var key) || !Take(')'))
                {
                    Broken = true;
                    return false;
                }

                evaluate = () => Price(key);
                return true;
            }

            evaluate = () => Primitive(token);
            return true;
        }

        private bool TryProperty(out Func<double> evaluate)
        {
            evaluate = Zero;
            if (!IsNameStart(Peek()))
                return false;

            var mark = _index;
            if (!TakeName(out var raw))
                return false;

            var name = LabelText(raw);
            if (name.Length == 0)
                return false;

            if (name == raw && IsKeyword(name))
            {
                _index = mark;
                return false;
            }

            evaluate = () =>
            {
                var found = _lookup(name);
                if (found is null)
                {
                    Failed = true;
                    return 0;
                }

                return found.Value;
            };
            return true;
        }

        private double ParentValue(string? label)
        {
            if (_scope.Parent is null || string.IsNullOrEmpty(label))
                return 0;

            return _scope.Parent.TryGetValue(label, out var value) ? value : 0;
        }

        private double Sum(string label)
        {
            if (_scope.Children is null || _scope.Children.Count == 0)
                return 0;

            var sum = 0.0;
            foreach (var child in _scope.Children)
            {
                if (child is not null && child.TryGetValue(label, out var value))
                    sum += value;
            }

            return sum;
        }

        private double Extreme(string label, bool smallest)
        {
            if (_scope.Children is null || _scope.Children.Count == 0)
                return 0;

            var any = false;
            var best = 0.0;
            foreach (var child in _scope.Children)
            {
                if (child is null || !child.TryGetValue(label, out var value))
                    continue;

                if (!any || (smallest ? value < best : value > best))
                {
                    best = value;
                    any = true;
                }
            }

            return any ? best : 0;
        }

        private double Price(string key)
        {
            if (_scope.Prices is null)
                return 0;

            return _scope.Prices.TryGetValue(key, out var value) ? value : 0;
        }

        private double Primitive(string token)
        {
            if (token == "_Scale" && _scope.Scale is double scale)
                return scale;

            if (_scope.Named is not null && _scope.Named.TryGetValue(token, out var value))
                return value;

            return 0;
        }

        private bool TakeLabel(out string label)
        {
            Skip();
            if (!TakeName(out var raw))
            {
                label = "";
                return false;
            }

            label = LabelText(raw);
            return label.Length > 0;
        }

        private static string LabelText(string raw)
        {
            return raw.Replace("[", "").Replace("]", "").Trim();
        }

        private bool TakeName(out string name)
        {
            var start = _index;
            SkipBrackets();
            if (!TakeWord())
            {
                _index = start;
                name = "";
                return false;
            }

            while (true)
            {
                var word = _index;
                var spaced = false;
                while (_index < _text.Length && _text[_index] == ' ')
                {
                    _index++;
                    spaced = true;
                }

                SkipBrackets();
                if (!spaced || AtKeyword() || !TakeWord())
                {
                    _index = word;
                    break;
                }
            }

            SkipBrackets();
            name = _text[start.._index];
            return true;
        }

        private bool TakeWord()
        {
            if (_index >= _text.Length || !IsNameChar(_text[_index]))
                return false;

            _index++;
            while (_index < _text.Length && IsNameChar(_text[_index]))
                _index++;

            return true;
        }

        private bool TakeIdent(out string word)
        {
            var start = _index;
            if (!TakeWord())
            {
                word = "";
                return false;
            }

            word = _text[start.._index];
            return true;
        }

        private bool Take(char expected)
        {
            Skip();
            if (Peek() != expected)
                return false;

            _index++;
            return true;
        }

        private bool TryCompareOp(out string op)
        {
            Skip();
            if (StartsWith("<>") || StartsWith(">=") || StartsWith("<="))
            {
                op = _text.Substring(_index, 2);
                _index += 2;
                return true;
            }

            var current = Peek();
            if (current is '=' or '>' or '<')
            {
                op = current.ToString();
                _index++;
                return true;
            }

            op = "";
            return false;
        }

        private bool Match(string word)
        {
            if (!AtWord(word))
                return false;

            _index += word.Length;
            return true;
        }

        private bool AtWord(string word)
        {
            Skip();
            if (_index + word.Length > _text.Length)
                return false;

            if (!string.Equals(_text.Substring(_index, word.Length), word, StringComparison.Ordinal))
                return false;

            var after = _index + word.Length;
            return after >= _text.Length || !IsNameChar(_text[after]);
        }

        private bool AtKeyword()
        {
            return AtWord("elseif")
                || AtWord("else")
                || AtWord("then")
                || AtWord("if")
                || AtWord("AND")
                || AtWord("OR")
                || AtWord("NOT");
        }

        private static bool IsKeyword(string name)
        {
            return name is "if" or "then" or "elseif" or "else" or "AND" or "OR" or "NOT";
        }

        private bool PeekSkip(char expected)
        {
            var mark = _index;
            Skip();
            var found = Peek() == expected;
            _index = mark;
            return found;
        }

        private bool StartsWith(string token)
        {
            return _index + token.Length <= _text.Length
                && string.Equals(_text.Substring(_index, token.Length), token, StringComparison.Ordinal);
        }

        private static bool IsNameStart(char letter)
        {
            return letter == '[' || letter == '!' || letter == '_' || char.IsLetter(letter);
        }

        private static bool IsNameChar(char letter)
        {
            return letter == '!' || letter == '_' || char.IsLetter(letter) || char.IsDigit(letter);
        }

        private bool IsNumberStart(char current)
        {
            if (char.IsDigit(current))
                return true;

            return current == '.'
                && _index + 1 < _text.Length
                && char.IsDigit(_text[_index + 1]);
        }

        private void SkipBrackets()
        {
            while (_index < _text.Length && (_text[_index] == '[' || _text[_index] == ']'))
                _index++;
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

        private static double Zero()
        {
            return 0;
        }
    }
}
