using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.Grid.Helpers;
using Workbench.Data;

namespace Workbench.Editor;

public partial class PlaygroundView : UserControl
{
    private PlaygroundRow? _row;

    private string _column = "";

    private string? _typed;

    private string _origin = "";

    public PlaygroundView()
    {
        InitializeComponent();
        PlaygroundGrid.CurrentCellValidating += CellValidating;
    }

    private void Shown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
            LoadRows();
    }

    private void LoadRows()
    {
        PlaygroundGrid.ItemsSource = new ObservableCollection<PlaygroundRow>(new AppCatalog().ReadPlayground());
    }

    private void CellBegin(object sender, CurrentCellBeginEditEventArgs e)
    {
        _row = PlaygroundGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as PlaygroundRow;
        _column = e.Column?.MappingName ?? "";
        _typed = null;
        _origin = _row is null ? "" : Read(_row, _column);
    }

    private void CellValidating(object? sender, CurrentCellValidatingEventArgs e)
    {
        _typed = e.NewValue?.ToString() ?? "";
        if (_column.Length == 0)
            _column = e.Column?.MappingName ?? "";
    }

    private void CellEnd(object sender, CurrentCellEndEditEventArgs e)
    {
        var row = _row ?? PlaygroundGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as PlaygroundRow;
        var column = _column;
        var text = _typed ?? (row is null ? null : Read(row, column));
        var origin = _origin;
        _row = null;
        _column = "";
        _typed = null;
        _origin = "";
        if (row is null || column.Length == 0 || text is null)
            return;

        if (string.Equals(text, origin, StringComparison.Ordinal))
            return;

        if (!Apply(row, column, text))
            return;

        new AppCatalog().WritePlayground(row, column);
    }

    private static string Read(PlaygroundRow row, string column)
    {
        return column switch
        {
            "Name" => row.Name,
            "Value" => row.Value,
            "Number" => row.Number.ToString(CultureInfo.InvariantCulture),
            _ => ""
        };
    }

    private static bool Apply(PlaygroundRow row, string column, string text)
    {
        switch (column)
        {
            case "Name":
                row.Name = text;
                return true;
            case "Value":
                row.Value = text;
                return true;
            case "Number":
                if (!long.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                    return false;

                row.Number = number;
                return true;
            default:
                return false;
        }
    }
}
