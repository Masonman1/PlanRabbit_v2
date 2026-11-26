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

        DeveloperGrid.ItemsSource = rows;
    }

    private void CellBegin(object sender, CurrentCellBeginEditEventArgs e)
    {
        _row = DeveloperGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as DeveloperRow;
        _column = e.Column?.MappingName ?? "";
        _typed = null;
        _origin = _row is null ? "" : _row.Formula ?? "";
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
        var text = _typed;
        var origin = _origin;
        var rowIndex = e.RowColumnIndex.RowIndex;
        _row = null;
        _column = "";
        _typed = null;
        _origin = "";
        if (row is null || column != "Formula" || text is null)
            return;

        if (string.Equals(text, origin, StringComparison.Ordinal))
            return;

        if (row.Group.Length == 0 || row.Name.Length == 0)
        {
            Restore(row, origin, rowIndex, "The value was not saved.");
            return;
        }

        var catalog = new AppCatalog();
        int written;
        try
        {
            written = catalog.WriteDefaultProperty(
                new PropertyRecord
                {
                    Group = row.Group,
                    Label = row.Name,
                    Formula = text
                },
                "Formula");
        }
        catch (Exception error)
        {
            var message = string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
            Restore(row, origin, rowIndex, message);
            return;
        }

        if (written == 0)
        {
            Restore(row, origin, rowIndex, "The value was not saved.");
            return;
        }

        var stored = catalog.ReadDefaultProperty(row.Group, row.Name);
        if (stored is null)
            return;

        ApplyStored(row, stored);
        DeveloperGrid.UpdateDataRow(rowIndex);
    }

    private void Restore(DeveloperRow row, string origin, int rowIndex, string message)
    {
        row.Formula = origin;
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
        row.OutputUnits = stored.Units ?? "";
        row.Lock = stored.Locked ? "True" : "False";
        row.Lightbulb = stored.Input.ToString(CultureInfo.InvariantCulture);
        row.AdvancedGroup = stored.AdvancedGroup ?? "";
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
