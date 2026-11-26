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
    private PropertyRecord? _row;

    private string _column = "";

    private string? _typed;

    private string _origin = "";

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
        DeveloperGrid.ItemsSource = new ObservableCollection<PropertyRecord>(new AppCatalog().ReadDefaultProperties());
    }

    private void CellBegin(object sender, CurrentCellBeginEditEventArgs e)
    {
        _row = DeveloperGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as PropertyRecord;
        _column = e.Column?.MappingName ?? "";
        _typed = null;
        _origin = _row is null ? "" : Read(_row, _column);
    }

    private void CellValidating(object? sender, CurrentCellValidatingEventArgs e)
    {
        _typed = e.NewValue?.ToString() ?? "";
        if (_column.Length == 0)
            _column = e.Column?.MappingName ?? "";

        if (_column == "Locked")
            e.NewValue = LockedText(_typed) ? "True" : "False";
        else if (_column is "Input" or "OrderIndex" && !WholeNumber(_typed, out _))
            e.NewValue = _origin;
    }

    private void CellEnd(object sender, CurrentCellEndEditEventArgs e)
    {
        var row = _row ?? DeveloperGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as PropertyRecord;
        var column = _column;
        var text = _typed;
        var origin = _origin;
        var rowIndex = e.RowColumnIndex.RowIndex;
        _row = null;
        _column = "";
        _typed = null;
        _origin = "";
        if (row is null || column.Length == 0 || text is null)
            return;

        if (!Editable(column))
            return;

        if (string.Equals(text, origin, StringComparison.Ordinal))
            return;

        if (!Apply(row, column, text))
        {
            Restore(row, column, origin, rowIndex, column + " must be a number.");
            return;
        }

        var catalog = new AppCatalog();
        int written;
        try
        {
            written = catalog.WriteDefaultProperty(row, column);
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

        var stored = catalog.ReadDefaultProperty(row.Group, row.Label);
        if (stored is null)
            return;

        ApplyStored(row, stored);
        DeveloperGrid.UpdateDataRow(rowIndex);
    }

    private void Restore(PropertyRecord row, string column, string origin, int rowIndex, string message)
    {
        Apply(row, column, origin);
        DeveloperGrid.UpdateDataRow(rowIndex);
        var owner = Window.GetWindow(this);
        if (owner is null)
            MessageBox.Show(message, "Developer", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            MessageBox.Show(owner, message, "Developer", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private static bool Editable(string column)
    {
        return column is "ValueType"
            or "Formula"
            or "Input"
            or "InputCondition"
            or "Units"
            or "OrderIndex"
            or "FormPlacement"
            or "Locked"
            or "AdvancedGroup";
    }

    private static string Read(PropertyRecord row, string column)
    {
        return column switch
        {
            "ValueType" => row.ValueType,
            "Formula" => row.Formula,
            "Input" => row.Input.ToString(CultureInfo.InvariantCulture),
            "InputCondition" => row.InputCondition,
            "Units" => row.Units,
            "OrderIndex" => row.OrderIndex.ToString(CultureInfo.InvariantCulture),
            "FormPlacement" => row.FormPlacement,
            "Locked" => row.Locked ? "True" : "False",
            "AdvancedGroup" => row.AdvancedGroup,
            _ => ""
        };
    }

    private static bool Apply(PropertyRecord row, string column, string text)
    {
        switch (column)
        {
            case "ValueType":
                row.ValueType = text;
                return true;
            case "Formula":
                row.Formula = text;
                return true;
            case "Input":
                if (!WholeNumber(text, out var input))
                    return false;

                row.Input = input;
                return true;
            case "InputCondition":
                row.InputCondition = text;
                return true;
            case "Units":
                row.Units = text;
                return true;
            case "OrderIndex":
                if (!WholeNumber(text, out var order))
                    return false;

                row.OrderIndex = order;
                return true;
            case "FormPlacement":
                row.FormPlacement = text;
                return true;
            case "Locked":
                row.Locked = LockedText(text);
                return true;
            case "AdvancedGroup":
                row.AdvancedGroup = text;
                return true;
            default:
                return false;
        }
    }

    private static bool WholeNumber(string text, out int number)
    {
        return int.TryParse((text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
    }

    private static bool LockedText(string text)
    {
        var token = (text ?? "").Trim();
        return token.Equals("1", StringComparison.OrdinalIgnoreCase)
            || token.Equals("true", StringComparison.OrdinalIgnoreCase)
            || token.Equals("yes", StringComparison.OrdinalIgnoreCase);
    }

    private static void ApplyStored(PropertyRecord row, PropertyRecord stored)
    {
        row.Group = stored.Group;
        row.AdvancedGroup = stored.AdvancedGroup;
        row.Label = stored.Label;
        row.ValueType = stored.ValueType;
        row.Formula = stored.Formula;
        row.Input = stored.Input;
        row.InputCondition = stored.InputCondition;
        row.Units = stored.Units;
        row.OrderIndex = stored.OrderIndex;
        row.FormPlacement = stored.FormPlacement;
        row.Locked = stored.Locked;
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
}
