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
                    ApplyComputed(rows, false);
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
        if (column == "Formula" && GridRows() is ObservableCollection<AdvancedRow> formulaRows)
            ApplyComputed(formulaRows, true);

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

    private Dictionary<string, string> Compute(ObservableCollection<AdvancedRow> rows)
    {
        var items = new List<(string? Name, string? Formula)>(rows.Count);
        foreach (var item in rows)
            items.Add((item.Name, item.Formula));

        return FormulaMath.Results(items);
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
