using System.Collections.ObjectModel;
using System.ComponentModel;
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
    public AdvancedTree()
    {
        InitializeComponent();
        AdvancedGrid.CurrentCellValidating += CellValidating;
        AdvancedGrid.CommitOrder = StoreOrder;
    }

    internal void Load()
    {
        var rows = new ObservableCollection<AdvancedRow>();
        var instanceId = OpenInstanceId();
        try
        {
            if (instanceId.Length > 0)
            {
                var store = OpenStore();
                if (store is not null)
                {
                    foreach (var record in store.ReadInstanceProperties(instanceId))
                        AddRecord(rows, record);
                    AdvancedGrid.Compute(rows);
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
                AdvancedGrid.Compute(rows);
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
        var row = AdvancedGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as AdvancedRow;
        var column = e.Column?.MappingName ?? "";
        AdvancedGrid.Session.Clear();
        if (row is null || column == "Result" || Primitive(row.Name) || StoredColumn(column).Length == 0)
        {
            e.Cancel = true;
            return;
        }

        var origin = ValueOf(row, column);
        var keyName = row.Name ?? "";
        var instanceId = OpenInstanceId();
        if (instanceId.Length > 0)
        {
            AdvancedGrid.Session.Begin(
                row,
                column,
                origin,
                keyName,
                instanceId,
                "",
                "",
                CellEdit.Bag.Instance);
            return;
        }

        if (TemplateTool(out var kind, out var toolId))
        {
            AdvancedGrid.Session.Begin(
                row,
                column,
                origin,
                keyName,
                "",
                toolId,
                row.Group ?? "",
                kind == FormBagKind.CustomTool ? CellEdit.Bag.ToolBag : CellEdit.Bag.DefaultProperty);
            return;
        }

        e.Cancel = true;
    }

    private void CellValidating(object? sender, CurrentCellValidatingEventArgs e)
    {
        AdvancedGrid.Session.Note(e.NewValue?.ToString() ?? "", e.Column?.MappingName ?? "");
    }

    private void CellEnd(object sender, CurrentCellEndEditEventArgs e)
    {
        var session = AdvancedGrid.Session;
        var row = session.Row as AdvancedRow
            ?? AdvancedGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as AdvancedRow;
        var column = session.Column;
        var text = session.Typed ?? (row is null ? null : ValueOf(row, column));
        var origin = session.Origin;
        var instanceId = session.InstanceId;
        var toolId = session.ToolId;
        var group = session.Group;
        var keyName = session.KeyName;
        var write = session.Target;
        var open = session.Open;
        var rowIndex = e.RowColumnIndex.RowIndex;
        session.Clear();
        if (!open || row is null || text is null || StoredColumn(column).Length == 0)
            return;

        if (column == "Name" || column == "Lock" || column == "Lightbulb")
            text = text.Trim();

        if (string.Equals(text, origin, StringComparison.Ordinal))
        {
            Assign(row, column, origin);
            AdvancedGrid.UpdateDataRow(rowIndex);
            AdvancedGrid.Compute();
            return;
        }

        if (keyName.Length == 0 || Primitive(keyName) || (write == CellEdit.Bag.DefaultProperty && group.Length == 0))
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
                case CellEdit.Bag.DefaultProperty:
                    var catalog = new AppCatalog();
                    written = catalog.WriteDefaultProperty(
                        record,
                        StoredColumn(column),
                        column == "Name" ? keyName : null);
                    stored = written == 0
                        ? null
                        : catalog.ReadDefaultProperty(record.Group, record.Label);
                    break;
                case CellEdit.Bag.ToolBag:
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
                case CellEdit.Bag.Instance:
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
                        var results = AdvancedGrid.Compute();
                        written = WriteInstanceResults(
                            store,
                            instanceId,
                            keyName,
                            record.Formula ?? "",
                            results);
                        stored = written == 0
                            ? null
                            : store.ReadInstanceProperty(instanceId, keyName);
                    }
                    else
                    {
                        written = store.WriteBagColumn(
                            instanceId,
                            record,
                            StoredColumn(column),
                            column == "Name" ? keyName : null);
                        stored = written == 0
                            ? null
                            : store.ReadInstanceProperty(
                                instanceId,
                                column == "Name" ? record.Label : keyName);
                        if (written != 0 && stored is not null)
                        {
                            ApplyStored(row, stored);
                            var results = AdvancedGrid.Compute();
                            WriteInstanceResults(
                                store,
                                instanceId,
                                stored.Label ?? "",
                                stored.Formula ?? "",
                                results);
                        }
                    }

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
        if (write != CellEdit.Bag.Instance)
            AdvancedGrid.Compute();

        AdvancedGrid.UpdateDataRow(rowIndex);
    }

    private static int WriteInstanceResults(
        GeometryStore store,
        string instanceId,
        string label,
        string formula,
        IReadOnlyDictionary<string, string> results)
    {
        if (label.Length == 0 || Primitive(label))
            return 0;

        return store.WriteFormulaResults(instanceId, label, formula, results);
    }

    private bool StoreOrder(IReadOnlyList<object> order)
    {
        var instanceId = OpenInstanceId();
        var instance = instanceId.Length > 0;
        var kind = FormBagKind.DefaultTool;
        var toolId = "";
        if (!instance && !TemplateTool(out kind, out toolId))
            return false;

        var records = new List<PropertyRecord>();
        for (var i = 0; i < order.Count; i++)
        {
            if (order[i] is not AdvancedRow row)
                continue;

            var label = row.Name ?? "";
            if (label.Length == 0 || Primitive(label))
                continue;

            if (!instance && kind != FormBagKind.CustomTool && (row.Group ?? "").Length == 0)
                continue;

            records.Add(new PropertyRecord
            {
                Group = row.Group ?? "",
                Label = label,
                OrderIndex = i
            });
        }

        if (records.Count == 0)
            return false;

        try
        {
            int written;
            if (instance)
            {
                var store = OpenStore();
                if (store is null)
                    return false;

                written = store.WriteInstanceOrder(instanceId, records);
            }
            else
            {
                var catalog = new AppCatalog();
                written = kind == FormBagKind.CustomTool
                    ? catalog.WriteToolOrder(toolId, records)
                    : catalog.WriteDefaultOrder(records);
            }

            if (written != records.Count)
                return false;
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return false;
        }

        Load();
        return true;
    }

    private void Restore(AdvancedRow row, string column, string origin, int rowIndex, string message)
    {
        Assign(row, column, origin);
        AdvancedGrid.UpdateDataRow(rowIndex);
        AdvancedGrid.Compute();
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

    internal sealed class AdvancedRow : IComputedRow, INotifyPropertyChanged
    {
        private string _name = "";

        private string _formula = "";

        private string _inputUnits = "";

        private string _result = "";

        private string _outputUnits = "";

        private string _lock = "";

        private string _lightbulb = "";

        private string _advancedGroup = "";

        private string _group = "";

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Name
        {
            get => _name;
            set => Set(ref _name, value, nameof(Name));
        }

        public string Formula
        {
            get => _formula;
            set => Set(ref _formula, value, nameof(Formula));
        }

        public string InputUnits
        {
            get => _inputUnits;
            set => Set(ref _inputUnits, value, nameof(InputUnits));
        }

        public string Result
        {
            get => _result;
            set => Set(ref _result, value, nameof(Result));
        }

        public string OutputUnits
        {
            get => _outputUnits;
            set => Set(ref _outputUnits, value, nameof(OutputUnits));
        }

        public string Lock
        {
            get => _lock;
            set => Set(ref _lock, value, nameof(Lock));
        }

        public string Lightbulb
        {
            get => _lightbulb;
            set => Set(ref _lightbulb, value, nameof(Lightbulb));
        }

        public string AdvancedGroup
        {
            get => _advancedGroup;
            set => Set(ref _advancedGroup, value, nameof(AdvancedGroup));
        }

        public string Group
        {
            get => _group;
            set => Set(ref _group, value, nameof(Group));
        }

        private void Set(ref string field, string value, string name)
        {
            if (string.Equals(field, value, StringComparison.Ordinal))
                return;

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
