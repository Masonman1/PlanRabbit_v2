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

        DeveloperGrid.Compute(rows);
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

    private sealed class DeveloperRow : IComputedRow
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
