using Syncfusion.Data;
using Syncfusion.UI.Xaml.Grid;

namespace Workbench.Editor;

public class PropertyGrid : SfDataGrid
{
    private bool _committing;

    public event EventHandler<CurrentCellEndEditEventArgs>? CellCommitted;

    public PropertyGrid()
    {
        AllowEditing = true;
        AllowSorting = false;
        AllowDraggingColumns = false;
        AllowGrouping = true;
        AutoExpandGroups = true;
        ColumnSizer = GridLengthUnitType.Star;
        SelectionMode = GridSelectionMode.Single;
        SelectionUnit = GridSelectionUnit.Cell;
        ShowGroupDropArea = false;
        LiveDataUpdateMode = LiveDataUpdateMode.AllowDataShaping;
        CurrentCellEndEdit += CommitCell;
    }

    private void CommitCell(object? sender, CurrentCellEndEditEventArgs e)
    {
        if (_committing)
            return;

        _committing = true;
        try
        {
            SelectionController.CurrentCellManager.EndEdit(true);
            Dispatcher.BeginInvoke(
                new Action(() => CellCommitted?.Invoke(this, e)),
                System.Windows.Threading.DispatcherPriority.Background);
        }
        finally
        {
            _committing = false;
        }
    }
}
