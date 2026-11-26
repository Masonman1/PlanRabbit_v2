using System.Collections.ObjectModel;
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

    private void CellEnd(object sender, CurrentCellEndEditEventArgs e)
    {
        if (DeveloperGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) is not PropertyRecord row)
            return;

        var column = ColumnAt(e);
        if (!Editable(column))
            return;

        var catalog = new AppCatalog();
        catalog.WriteDefaultProperty(row, column);
        var stored = catalog.ReadDefaultProperty(row.Group, row.Label);
        if (stored is null)
            return;

        ApplyStored(row, stored);
        DeveloperGrid.UpdateDataRow(e.RowColumnIndex.RowIndex);
    }

    private string ColumnAt(CurrentCellEndEditEventArgs e)
    {
        var index = e.RowColumnIndex.ColumnIndex;
        if (index < 0 || index >= DeveloperGrid.Columns.Count)
            return "";

        return DeveloperGrid.Columns[index].MappingName ?? "";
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
