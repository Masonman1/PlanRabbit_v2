using System.Collections.ObjectModel;
using Workbench.Domain;
using System.Windows;
using System.Windows.Controls;
using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.Grid.Helpers;

namespace Workbench.Editor;

public partial class InputView : UserControl
{
    private GeometryPrimitive.Target _target = GeometryPrimitive.Target.Empty;

    private string _folder = "";

    public InputView()
    {
        InitializeComponent();
        InputGrid.CurrentCellValidating += CellValidating;
    }

    internal void Commit()
    {
        InputGrid.SelectionController?.CurrentCellManager?.EndEdit(true);
    }

    internal void Show(ObservableCollection<AdvancedTree.AdvancedRow> rows, GeometryPrimitive.Target target, string? jobFolder)
    {
        _target = target;
        _folder = jobFolder ?? "";
        InputGrid.ItemsSource = rows;
        InputGrid.Compute(target, _folder, rows);
    }

    private void CellBegin(object sender, CurrentCellBeginEditEventArgs e)
    {
        var row = InputGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as AdvancedTree.AdvancedRow;
        var column = e.Column?.MappingName ?? "";
        InputGrid.Session.Clear();
        if (row is null || GeometryPrimitive.Is(row.Name) || ColumnOf(column).Length == 0)
        {
            e.Cancel = true;
            return;
        }

        InputGrid.Session.Begin(
            row,
            column,
            ValueOf(row, column),
            row.Name ?? "",
            "",
            "",
            "",
            CellEdit.Bag.None);
    }

    private void CellValidating(object? sender, CurrentCellValidatingEventArgs e)
    {
        InputGrid.Session.Note(e.NewValue?.ToString() ?? "", e.Column?.MappingName ?? "");
    }

    private void CellEnd(object sender, CurrentCellEndEditEventArgs e)
    {
        var session = InputGrid.Session;
        var row = session.Row as AdvancedTree.AdvancedRow
            ?? InputGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as AdvancedTree.AdvancedRow;
        var column = session.Column;
        var text = session.Typed ?? (row is null ? null : ValueOf(row, column));
        var origin = session.Origin;
        var open = session.Open;
        var rowIndex = e.RowColumnIndex.RowIndex;
        session.Clear();
        if (!open || row is null || text is null || ColumnOf(column).Length == 0)
            return;

        if (column == "Name")
            text = text.Trim();

        if (column == "Name" && text.Length == 0)
        {
            Restore(row, column, origin, rowIndex);
            return;
        }

        if (string.Equals(text, origin, StringComparison.Ordinal))
        {
            Assign(row, column, origin);
            InputGrid.UpdateDataRow(rowIndex);
            InputGrid.Compute(_target, _folder);
            return;
        }

        Assign(row, column, text);
        InputGrid.Compute(_target, _folder);
        InputGrid.UpdateDataRow(rowIndex);
    }

    private void Restore(AdvancedTree.AdvancedRow row, string column, string origin, int rowIndex)
    {
        Assign(row, column, origin);
        InputGrid.UpdateDataRow(rowIndex);
        InputGrid.Compute(_target, _folder);
        var owner = Window.GetWindow(this);
        if (owner is null)
            MessageBox.Show("The value was not saved.", "Input", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            MessageBox.Show(owner, "The value was not saved.", "Input", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private static string ColumnOf(string column)
    {
        return column is "Name" or "Formula" or "OutputUnits" ? column : "";
    }

    private static string ValueOf(AdvancedTree.AdvancedRow row, string column)
    {
        return column switch
        {
            "Name" => row.Name ?? "",
            "Formula" => row.Formula ?? "",
            "OutputUnits" => row.OutputUnits ?? "",
            _ => ""
        };
    }

    private static void Assign(AdvancedTree.AdvancedRow row, string column, string value)
    {
        switch (column)
        {
            case "Name":
                row.Name = value;
                break;
            case "Formula":
                row.Formula = value;
                break;
            case "OutputUnits":
                row.OutputUnits = value;
                break;
        }
    }
}
