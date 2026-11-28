using System.Collections;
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

public partial class DeveloperView : UserControl
{
    public DeveloperView()
    {
        InitializeComponent();
        DeveloperGrid.CurrentCellValidating += CellValidating;
        DeveloperGrid.CommitOrder = StoreOrder;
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

        DeveloperGrid.Compute(rows);
        DeveloperGrid.ItemsSource = rows;
    }

    private void CellBegin(object sender, CurrentCellBeginEditEventArgs e)
    {
        var row = DeveloperGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as DeveloperRow;
        var column = e.Column?.MappingName ?? "";
        DeveloperGrid.Session.Clear();
        if (row is null || column == "Result" || Primitive(row.Name))
        {
            e.Cancel = true;
            return;
        }

        DeveloperGrid.Session.Begin(
            row,
            column,
            ValueOf(row, column),
            row.Name ?? "",
            "",
            "",
            row.Group ?? "",
            CellEdit.Bag.DefaultProperty);
    }

    private void CellValidating(object? sender, CurrentCellValidatingEventArgs e)
    {
        DeveloperGrid.Session.Note(e.NewValue?.ToString() ?? "", e.Column?.MappingName ?? "");
    }

    private void CellEnd(object sender, CurrentCellEndEditEventArgs e)
    {
        var session = DeveloperGrid.Session;
        var row = session.Row as DeveloperRow
            ?? DeveloperGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as DeveloperRow;
        var column = session.Column;
        var text = session.Typed ?? (row is null ? null : ValueOf(row, column));
        var origin = session.Origin;
        var keyGroup = session.Group;
        var keyName = session.KeyName;
        var write = session.Target;
        var open = session.Open;
        var rowIndex = e.RowColumnIndex.RowIndex;
        session.Clear();
        if (!open || write != CellEdit.Bag.DefaultProperty || row is null || text is null || StoredColumn(column).Length == 0)
            return;

        if (column == "Name" || column == "Lock" || column == "Lightbulb")
            text = text.Trim();

        if (string.Equals(text, origin, StringComparison.Ordinal))
        {
            Assign(row, column, origin);
            DeveloperGrid.UpdateDataRow(rowIndex);
            DeveloperGrid.Compute();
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
        {
            DeveloperGrid.Compute();
            return;
        }

        if (column == "Group")
        {
            LoadRows();
            return;
        }

        ApplyStored(row, stored);
        DeveloperGrid.Compute();
        DeveloperGrid.UpdateDataRow(rowIndex);
    }

    private bool StoreOrder()
    {
        if (DeveloperGrid.ItemsSource is not IList list)
            return false;

        var records = new List<PropertyRecord>();
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i] is not DeveloperRow row)
                continue;

            var label = row.Name ?? "";
            var group = row.Group ?? "";
            if (label.Length == 0 || group.Length == 0 || Primitive(label))
                continue;

            records.Add(new PropertyRecord
            {
                Group = group,
                Label = label,
                OrderIndex = i
            });
        }

        if (records.Count == 0)
            return false;

        try
        {
            return new AppCatalog().WriteDefaultOrder(records) == records.Count;
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return false;
        }
    }

    private void Restore(DeveloperRow row, string column, string origin, int rowIndex, string message)
    {
        Assign(row, column, origin);
        DeveloperGrid.UpdateDataRow(rowIndex);
        DeveloperGrid.Compute();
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

    private sealed class DeveloperRow : IComputedRow, INotifyPropertyChanged
    {
        private string _group = "";

        private string _name = "";

        private string _formula = "";

        private string _inputUnits = "";

        private string _result = "";

        private string _outputUnits = "";

        private string _lock = "";

        private string _lightbulb = "";

        private string _advancedGroup = "";

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Group
        {
            get => _group;
            set => Set(ref _group, value, nameof(Group));
        }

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

        private void Set(ref string field, string value, string name)
        {
            if (string.Equals(field, value, StringComparison.Ordinal))
                return;

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
