using System.Collections.ObjectModel;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.Grid.Helpers;
using Workbench.Data;

namespace Workbench.Editor;

public partial class AdvancedTree : UserControl
{
    private AdvancedRow? _row;

    private string _column = "";

    private string? _typed;

    private string _origin = "";

    private string _instanceId = "";

    private string _toolId = "";

    private string _group = "";

    private string _keyName = "";

    private BagWrite _write;

    private readonly HashSet<string> _entered = new(StringComparer.Ordinal);

    private ObservableCollection<AdvancedRow>? _formulaRows;

    public AdvancedTree()
    {
        InitializeComponent();
        AdvancedGrid.CurrentCellValidating += CellValidating;
    }

    internal void Load()
    {
        var rows = new ObservableCollection<AdvancedRow>();
        try
        {
            var instanceId = OpenInstanceId();
            if (instanceId.Length > 0)
            {
                var store = OpenStore();
                if (store is not null)
                {
                    foreach (var record in store.ReadInstanceProperties(instanceId))
                        AddRecord(rows, record);
                    PaintSaved(rows, store.ReadBagResults(instanceId), false);
                }
            }
            else if (TemplateTool(out var kind, out var toolId))
            {
                var catalog = new AppCatalog();
                var records = kind == FormBagKind.CustomTool
                    ? catalog.ReadToolBag(toolId)
                    : catalog.ReadToolProperties(toolId);
                foreach (var record in records)
                    AddRecord(rows, record);
                ApplyComputed(rows, false);
            }
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
        }

        AdvancedGrid.ItemsSource = rows;
    }

    private static void AddRecord(ObservableCollection<AdvancedRow> rows, PropertyRecord? record)
    {
        if (record is null || string.IsNullOrEmpty(record.Label))
            return;

        var row = new AdvancedRow();
        ApplyStored(row, record);
        rows.Add(row);
    }

    private void CellBegin(object sender, CurrentCellBeginEditEventArgs e)
    {
        _row = AdvancedGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as AdvancedRow;
        _column = e.Column?.MappingName ?? "";
        _typed = null;
        _origin = "";
        _instanceId = "";
        _toolId = "";
        _group = "";
        _keyName = "";
        _write = BagWrite.None;
        if (_row is null || _column == "Result" || Primitive(_row.Name) || StoredColumn(_column).Length == 0)
        {
            e.Cancel = true;
            _row = null;
            _column = "";
            return;
        }

        _origin = ValueOf(_row, _column);
        _keyName = _row.Name ?? "";
        _instanceId = OpenInstanceId();
        if (_instanceId.Length > 0)
        {
            _write = BagWrite.Instance;
            return;
        }

        if (TemplateTool(out var kind, out var toolId))
        {
            _toolId = toolId;
            _group = _row.Group ?? "";
            _write = kind == FormBagKind.CustomTool ? BagWrite.ToolBag : BagWrite.DefaultProperty;
            return;
        }

        e.Cancel = true;
        _row = null;
        _column = "";
    }

    private void CellValidating(object? sender, CurrentCellValidatingEventArgs e)
    {
        _typed = e.NewValue?.ToString() ?? "";
        if (_column.Length == 0)
            _column = e.Column?.MappingName ?? "";
    }

    private void CellEnd(object sender, CurrentCellEndEditEventArgs e)
    {
        var row = _row ?? AdvancedGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as AdvancedRow;
        var column = _column;
        var text = _typed ?? (row is null ? null : ValueOf(row, column));
        var origin = _origin;
        var instanceId = _instanceId;
        var toolId = _toolId;
        var group = _group;
        var keyName = _keyName;
        var write = _write;
        var rowIndex = e.RowColumnIndex.RowIndex;
        _row = null;
        _column = "";
        _typed = null;
        _origin = "";
        _instanceId = "";
        _toolId = "";
        _group = "";
        _keyName = "";
        _write = BagWrite.None;
        if (row is null || text is null || StoredColumn(column).Length == 0)
            return;

        if (column == "Name" || column == "Lock" || column == "Lightbulb")
            text = text.Trim();

        if (string.Equals(text, origin, StringComparison.Ordinal))
        {
            Assign(row, column, origin);
            AdvancedGrid.UpdateDataRow(rowIndex);
            return;
        }

        if (keyName.Length == 0 || Primitive(keyName) || (write == BagWrite.DefaultProperty && group.Length == 0))
        {
            Restore(row, column, origin, rowIndex, "The value was not saved.");
            return;
        }

        if (!TryFill(column, text, group, keyName, out var record))
        {
            Restore(row, column, origin, rowIndex, "The value was not saved.");
            return;
        }

        int written;
        PropertyRecord? stored;
        try
        {
            switch (write)
            {
                case BagWrite.DefaultProperty:
                    var catalog = new AppCatalog();
                    written = catalog.WriteDefaultProperty(
                        record,
                        StoredColumn(column),
                        column == "Name" ? keyName : null);
                    stored = written == 0
                        ? null
                        : catalog.ReadDefaultProperty(record.Group, record.Label);
                    break;
                case BagWrite.ToolBag:
                    if (toolId.Length == 0)
                    {
                        Restore(row, column, origin, rowIndex, "The value was not saved.");
                        return;
                    }

                    var tools = new AppCatalog();
                    if (column == "Formula")
                        written = tools.UpdateToolBagFormula(toolId, keyName, record.Formula);
                    else
                        written = tools.WriteToolBag(
                            toolId,
                            record,
                            StoredColumn(column),
                            column == "Name" ? keyName : null);
                    stored = written == 0
                        ? null
                        : tools.ReadToolBagRow(toolId, column == "Name" ? record.Label : keyName);
                    break;
                case BagWrite.Instance:
                    if (instanceId.Length == 0)
                    {
                        Restore(row, column, origin, rowIndex, "The value was not saved.");
                        return;
                    }

                    var store = OpenStore();
                    if (store is null)
                    {
                        Restore(row, column, origin, rowIndex, "The value was not saved.");
                        return;
                    }

                    if (column == "Formula")
                    {
                        Assign(row, column, record.Formula ?? "");
                        var shown = GridRows();
                        if (shown is null)
                        {
                            shown = new ObservableCollection<AdvancedRow>();
                            shown.Add(row);
                        }

                        written = store.WriteFormulaResults(
                            instanceId,
                            keyName,
                            record.Formula ?? "",
                            Compute(shown));
                    }
                    else
                    {
                        written = store.WriteBagColumn(
                            instanceId,
                            record,
                            StoredColumn(column),
                            column == "Name" ? keyName : null);
                    }

                    stored = written == 0
                        ? null
                        : store.ReadInstanceProperty(instanceId, column == "Name" ? record.Label : keyName);
                    break;
                default:
                    Restore(row, column, origin, rowIndex, "The value was not saved.");
                    return;
            }
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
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

        if (column == "Formula" || column == "Name")
        {
            FormOpener.NoteGridWrite(keyName);
            var noted = stored?.Label ?? record.Label;
            if (!string.Equals(keyName, noted, StringComparison.Ordinal))
                FormOpener.NoteGridWrite(noted);
        }

        if (stored is null || column == "AdvancedGroup")
        {
            Load();
            return;
        }

        ApplyStored(row, stored);
        if (column == "Formula")
        {
            if (write == BagWrite.Instance)
            {
                var savedRows = GridRows();
                var savedStore = OpenStore();
                if (savedRows is not null && savedStore is not null)
                    PaintSaved(savedRows, savedStore.ReadBagResults(instanceId), true);
            }
            else if (GridRows() is ObservableCollection<AdvancedRow> shown)
            {
                ApplyComputed(shown, true);
            }
        }

        AdvancedGrid.UpdateDataRow(rowIndex);
    }

    private void ApplyComputed(ObservableCollection<AdvancedRow> rows, bool refresh)
    {
        var results = Compute(rows);
        foreach (var item in rows)
        {
            var name = item.Name ?? "";
            item.Result = results.TryGetValue(name, out var text) ? text : "";
            if (refresh)
                RefreshRow(item);
        }
    }

    private void PaintSaved(ObservableCollection<AdvancedRow> rows, IReadOnlyDictionary<string, string> saved, bool refresh)
    {
        foreach (var item in rows)
        {
            var name = item.Name ?? "";
            item.Result = saved.TryGetValue(name, out var text) ? text ?? "" : "";
            if (refresh)
                RefreshRow(item);
        }
    }

    private Dictionary<string, string> Compute(ObservableCollection<AdvancedRow> rows)
    {
        var results = new Dictionary<string, string>(StringComparer.Ordinal);
        _formulaRows = rows;
        _entered.Clear();
        try
        {
            foreach (var item in rows)
            {
                var name = item.Name ?? "";
                if (name.Length == 0 || results.ContainsKey(name))
                    continue;

                if (Primitive(name))
                {
                    results[name] = Format(InstancePrimitives.Value(name));
                    continue;
                }

                results[name] = TryEvaluate(item.Formula, out var value) ? Format(value) : "";
            }
        }
        finally
        {
            _formulaRows = null;
            _entered.Clear();
        }

        return results;
    }

    private bool TryEvaluate(string? formula, out double result)
    {
        return FormulaMath.TryEvaluate(formula, Lookup, out result);
    }

    private double? Lookup(string name)
    {
        var wanted = (name ?? "").Trim();
        if (wanted.Length == 0)
            return null;

        if (wanted.StartsWith("!", StringComparison.Ordinal))
            return InstancePrimitives.Value(wanted);

        if (_formulaRows is null)
            return null;

        AdvancedRow? match = null;
        foreach (var item in _formulaRows)
        {
            if (!string.Equals((item.Name ?? "").Trim(), wanted, StringComparison.Ordinal))
                continue;

            match = item;
            break;
        }

        if (match is null)
            return null;

        var formula = match.Formula ?? "";
        if (string.IsNullOrEmpty(formula))
            return 0;

        if (!_entered.Add(wanted))
            return 0;

        try
        {
            TryEvaluate(formula, out var result);
            return result;
        }
        finally
        {
            _entered.Remove(wanted);
        }
    }

    private static string Format(double value)
    {
        return value.ToString("0.########", CultureInfo.InvariantCulture);
    }

    private ObservableCollection<AdvancedRow>? GridRows()
    {
        return AdvancedGrid.ItemsSource as ObservableCollection<AdvancedRow>;
    }

    private void RefreshRow(AdvancedRow row)
    {
        var index = AdvancedGrid.ResolveToRowIndex(row);
        if (index >= 0)
            AdvancedGrid.UpdateDataRow(index);
    }

    private void Restore(AdvancedRow row, string column, string origin, int rowIndex, string message)
    {
        Assign(row, column, origin);
        AdvancedGrid.UpdateDataRow(rowIndex);
        var owner = Window.GetWindow(this);
        if (owner is null)
            MessageBox.Show(message, "Advanced", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            MessageBox.Show(owner, message, "Advanced", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private static void ApplyStored(AdvancedRow row, PropertyRecord stored)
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
            default:
                return "";
        }
    }

    private static string ValueOf(AdvancedRow row, string column)
    {
        switch (column)
        {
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

    private static void Assign(AdvancedRow row, string column, string value)
    {
        switch (column)
        {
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

    private bool TemplateTool(out FormBagKind kind, out string toolId)
    {
        kind = FormBagKind.DefaultTool;
        toolId = "";
        if (Window.GetWindow(this) is not MainWindow window || !window.TemplateAdvancedOpen)
            return false;

        if (!FormOpener.IsOpen)
            return false;

        if (FormOpener.Kind is not (FormBagKind.DefaultTool or FormBagKind.CustomTool))
            return false;

        var id = FormOpener.ToolId ?? "";
        if (id.Length == 0)
            return false;

        kind = FormOpener.Kind;
        toolId = id;
        return true;
    }

    private static string OpenInstanceId()
    {
        if (!FormOpener.IsOpen || FormOpener.Kind != FormBagKind.ExistingInstance)
            return "";

        return FormOpener.InstanceId ?? "";
    }

    private static GeometryStore? OpenStore()
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return null;

        return new GeometryStore(Path.Combine(JobStore.OpenFolder, "project.sqlite"));
    }

    private static class FormulaMath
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

    internal sealed class AdvancedRow
    {
        public string Name { get; set; } = "";

        public string Formula { get; set; } = "";

        public string InputUnits { get; set; } = "";

        public string Result { get; set; } = "";

        public string OutputUnits { get; set; } = "";

        public string Lock { get; set; } = "";

        public string Lightbulb { get; set; } = "";

        public string AdvancedGroup { get; set; } = "";

        public string Group { get; set; } = "";
    }

    private enum BagWrite
    {
        None,
        Instance,
        DefaultProperty,
        ToolBag
    }
}
