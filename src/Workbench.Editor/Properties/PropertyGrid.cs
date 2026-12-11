using System.Collections;
using System.Collections.ObjectModel;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Syncfusion.Data;
using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.Grid.Helpers;
using Syncfusion.UI.Xaml.ScrollAxis;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public class PropertyGrid : SfDataGrid
{
    private const string KeyPrefix = "property-grid-columns";

    private bool _applying;

    private string _saved = "";

    internal CellEdit Session { get; } = new();

    internal Func<IReadOnlyList<object>, bool>? CommitOrder { get; set; }

    internal bool CustomLock { get; set; }

    private bool _onlyLit;

    private bool _showHidden;

    public PropertyGrid()
    {
        AllowResizingColumns = true;
        AllowDraggingRows = true;
        AllowDrop = true;
        RowDropIndicatorMode = DropIndicatorMode.Line;
        RowDragDropController = new GroupDrag(this);
        GridCopyPaste = new CellPaste(this);
        AlternatingRowStyle = AlternateRows();
        RowStyleSelector = new LockRows(this);
        var menu = new ContextMenu();
        menu.Opened += ShowColumns;
        HeaderContextMenu = menu;
        Loaded += ApplyWidths;
        ResizingColumns += ColumnResized;
    }

    internal Dictionary<string, string> Compute(GeometryPrimitive.Target target, string? jobFolder, IEnumerable? rows = null)
    {
        var source = rows ?? (ItemsSource as IEnumerable);
        PropertyColumns.ApplyScale(source);
        var list = new List<IComputedRow>();
        var items = new List<(string? Name, string? Formula, string? InputUnits, string? OutputUnits, string? Type, int DecimalPlaces)>();
        if (source is not null)
        {
            foreach (var entry in source)
            {
                if (entry is not IComputedRow row)
                    continue;

                list.Add(row);
                items.Add((row.Name, row.Formula, row.InputUnits, row.OutputUnits, row.Type, row.DecimalPlaces));
            }
        }

        var refresh = ReferenceEquals(source, ItemsSource);
        var results = FormulaMath.Results(items, target, jobFolder);
        foreach (var row in list)
        {
            var name = row.Name ?? "";
            row.Result = results.TryGetValue(name, out var text) ? text : "";
            if (!refresh)
                continue;

            var index = this.ResolveToRowIndex(row);
            if (index >= 0)
                this.UpdateDataRow(index);
        }

        return results;
    }

    private static Style AlternateRows()
    {
        var style = new Style(typeof(VirtualizingCellsControl));
        style.Setters.Add(new Setter(Control.BackgroundProperty, SystemColors.ControlLightBrush));
        return style;
    }

    private void ShowColumns(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu)
            return;

        menu.Items.Clear();
        foreach (var column in Columns)
        {
            if (PropertyColumns.StaysHidden(column.MappingName))
                continue;

            var caption = ColumnCaption(column);
            if (caption.Length == 0)
                continue;

            var item = new MenuItem
            {
                Header = caption,
                IsCheckable = true,
                IsChecked = !column.IsHidden,
                Tag = column
            };
            item.Click += ToggleColumn;
            menu.Items.Add(item);
        }
    }

    private void ToggleColumn(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item || item.Tag is not GridColumn column)
            return;

        var show = item.IsChecked == true;
        if (!show && !column.IsHidden && VisibleCount() <= 1)
        {
            item.IsChecked = true;
            return;
        }

        column.IsHidden = !show;
        SaveWidths();
    }

    private void ColumnResized(object? sender, ResizingColumnsEventArgs e)
    {
        if (e.Reason != ColumnResizingReason.Resized)
            return;

        SaveWidths();
    }

    private void ApplyWidths(object sender, RoutedEventArgs e)
    {
        try
        {
        while (true)
        {
            try
            {
                if (!File.Exists(AppCatalog.DefaultPath()))
                    return;

                var row = new AppPreference().Read(StorageKey());
                if (row is null)
                    return;

                var stored = row.Value ?? "";
                _applying = true;
                try
                {
                    foreach (var line in stored.Split('\n'))
                        ApplyLine(line.Trim());

                    _saved = stored;
                }
                finally
                {
                    _applying = false;
                }

                break;
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                break;
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                break;
            }
        }
        }
        finally
        {
            HideFixed();
        }
    }

    private void ApplyLine(string line)
    {
        if (!TryRead(line, out var name, out var width, out var hidden))
            return;

        var column = FindColumn(name);
        if (column is null)
            return;

        if (PropertyColumns.StaysHidden(name))
        {
            if (!double.IsNaN(width))
                column.Width = width;

            column.IsHidden = true;
            return;
        }

        if (!double.IsNaN(width))
            column.Width = width;

        column.IsHidden = hidden;
    }

    private void SaveWidths()
    {
        if (_applying)
            return;

        var lines = new List<string>();
        foreach (var column in Columns)
        {
            var name = column.MappingName ?? "";
            if (name.Length == 0)
                continue;

            var width = column.Width;
            var widthText = double.IsNaN(width)
                ? ""
                : width.ToString("0.########", CultureInfo.InvariantCulture);
            lines.Add(name + "|" + widthText + "|" + (column.IsHidden ? "1" : "0"));
        }

        var text = string.Join("\n", lines);
        if (string.Equals(text, _saved, StringComparison.Ordinal))
            return;

        if (!File.Exists(AppCatalog.DefaultPath()))
            return;

        while (true)
        {
            try
            {
                new AppPreference().Write(new Preference
                {
                    Key = StorageKey(),
                    Value = text
                });
                _saved = text;
                break;
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                break;
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                break;
            }
        }
    }

    private GridColumn? FindColumn(string name)
    {
        foreach (var column in Columns)
        {
            if (string.Equals(column.MappingName ?? "", name, StringComparison.Ordinal))
                return column;
        }

        return null;
    }

    private int VisibleCount()
    {
        var count = 0;
        foreach (var column in Columns)
        {
            if (!column.IsHidden)
                count++;
        }

        return count;
    }

    private string StorageKey()
    {
        var name = Name ?? "";
        if (name.Length == 0)
            return KeyPrefix;

        return KeyPrefix + "-" + name;
    }

    private static string ColumnCaption(GridColumn column)
    {
        if (column.HeaderText is { Length: > 0 } text)
            return text;

        return column.MappingName ?? "";
    }

    private static bool TryRead(string line, out string name, out double width, out bool hidden)
    {
        name = "";
        width = double.NaN;
        hidden = false;
        var parts = line.Split('|');
        if (parts.Length != 3 || parts[0].Length == 0)
            return false;

        name = parts[0];
        if (parts[1].Length > 0)
        {
            if (!double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out width)
                || !double.IsFinite(width)
                || width < 0)
                return false;
        }

        if (parts[2] == "1")
            hidden = true;
        else if (parts[2] != "0")
            return false;

        return true;
    }

    private bool CanDrop(
        DragEventArgs args,
        ObservableCollection<object>? records,
        RowColumnIndex index,
        DropPosition position)
    {
        if (CommitOrder is null || records is null || records.Count == 0 || position == DropPosition.None)
            return false;

        if (args.Data.GetDataPresent("SourceDataGrid")
            && !ReferenceEquals(args.Data.GetData("SourceDataGrid"), this))
            return false;

        var target = this.GetRecordAtRowIndex(index.RowIndex);
        if (target is null)
            return false;

        foreach (var record in records)
        {
            if (record is null || PropertyColumns.IsLocked(record) || !SameGroup(record, target))
                return false;
        }

        if (ItemsSource is IList list)
        {
            var planned = Plan(list, records, index, position);
            if (planned is not null && ShiftsLocked(list, planned))
                return false;
        }

        return true;
    }

    internal void ShowLit(bool onlyLit, bool showHidden)
    {
        if (View is not CollectionViewAdv view)
            return;

        _onlyLit = onlyLit;
        _showHidden = showHidden;
        view.Filter = IncludeRow;
        view.RefreshFilter(true);
    }

    internal void RefreshRows()
    {
        if (View is CollectionViewAdv view)
            view.Refresh();
    }

    private void HideFixed()
    {
        foreach (var column in Columns)
        {
            if (PropertyColumns.StaysHidden(column.MappingName))
                column.IsHidden = true;
        }
    }

    private bool IncludeRow(object row)
    {
        if (!_showHidden && PropertyColumns.IsRowHidden(row))
            return false;

        if (_onlyLit && !PropertyColumns.IsLit(row))
            return false;

        return true;
    }

    private static bool ShiftsLocked(IList list, List<object> planned)
    {
        var count = Math.Min(list.Count, planned.Count);
        for (var i = 0; i < count; i++)
        {
            if (ReferenceEquals(list[i], planned[i]))
                continue;

            if (PropertyColumns.IsLocked(list[i]) || PropertyColumns.IsLocked(planned[i]))
                return true;
        }

        return false;
    }

    private bool Reorder(ObservableCollection<object> records, RowColumnIndex index, DropPosition position)
    {
        if (CommitOrder is null || ItemsSource is not IList list)
            return false;

        var planned = Plan(list, records, index, position);
        if (planned is null)
            return false;

        return TryStoreOrder(planned);
    }

    private List<object>? Plan(
        IList list,
        ObservableCollection<object> records,
        RowColumnIndex index,
        DropPosition position)
    {
        var target = this.GetRecordAtRowIndex(index.RowIndex);
        if (target is null)
            return null;

        var planned = new List<object>(list.Count);
        for (var i = 0; i < list.Count; i++)
            planned.Add(list[i]!);

        var moved = false;
        foreach (var record in records)
        {
            if (record is null || ReferenceEquals(record, target))
                continue;

            var from = planned.IndexOf(record);
            var to = planned.IndexOf(target);
            if (from < 0 || to < 0)
                continue;

            if (position == DropPosition.DropBelow || position == DropPosition.DropHere)
                to++;

            if (from < to)
                to--;

            if (from == to)
                continue;

            planned.RemoveAt(from);
            planned.Insert(to, record);
            moved = true;
            if (position == DropPosition.DropBelow || position == DropPosition.DropHere)
                target = record;
        }

        return moved ? planned : null;
    }

    private bool TryStoreOrder(IReadOnlyList<object> order)
    {
        if (CommitOrder is null)
            return false;

        while (true)
        {
            try
            {
                return CommitOrder(order);
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return false;
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                return false;
            }
        }
    }

    private void ShowInsertionLine(RowColumnIndex index, DropPosition position)
    {
        if (RowGenerator?.Items is null)
            return;

        var edge = position == DropPosition.DropAbove
            ? VerticalAlignment.Top
            : VerticalAlignment.Bottom;
        foreach (var row in RowGenerator.Items)
        {
            if (row is null || row.Element is not DependencyObject element)
                continue;

            var line = FindDragLine(element);
            if (line is null)
                continue;

            if (row.RowIndex != index.RowIndex)
            {
                line.Visibility = Visibility.Collapsed;
                continue;
            }

            line.Visibility = Visibility.Visible;
            line.BorderThickness = new Thickness(0);
            line.Background = SystemColors.WindowTextBrush;
            line.Height = 3;
            line.VerticalAlignment = edge;
            line.HorizontalAlignment = HorizontalAlignment.Stretch;
            line.Margin = new Thickness(0);
            Panel.SetZIndex(line, 1);
        }
    }

    private bool SameGroup(object dragged, object target)
    {
        foreach (var column in GroupColumnDescriptions)
        {
            var name = column.ColumnName ?? "";
            if (name.Length == 0)
                continue;

            if (!string.Equals(GroupValue(dragged, name), GroupValue(target, name), StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    private static ObservableCollection<object>? DragRecords(DragEventArgs args)
    {
        if (!args.Data.GetDataPresent("Records"))
            return null;

        return args.Data.GetData("Records") as ObservableCollection<object>;
    }

    private static string GroupValue(object row, string name)
    {
        var property = row.GetType().GetProperty(name);
        return property?.GetValue(row)?.ToString() ?? "";
    }

    private static Border? FindDragLine(DependencyObject node)
    {
        if (node is Border border && border.Name == "PART_DragLineIndicator")
            return border;

        var count = VisualTreeHelper.GetChildrenCount(node);
        for (var i = 0; i < count; i++)
        {
            var found = FindDragLine(VisualTreeHelper.GetChild(node, i));
            if (found is not null)
                return found;
        }

        return null;
    }

    private void CopyCell()
    {
        if (!TrySelectedCell(out var row, out var column) || row is null || column is null)
            return;

        if (!TryReadCell(row, column, out var text))
            return;

        if (string.IsNullOrEmpty(text))
            return;

        try
        {
            Clipboard.SetText(text);
        }
        catch (ExternalException)
        {
        }
    }

    private void ReplaceCell(string text)
    {
        if (!TrySelectedCell(out var row, out var column) || row is null || column is null)
            return;

        var manager = SelectionController?.CurrentCellManager;
        if (manager is null)
            return;

        var rowIndex = this.ResolveToRowIndex(row);
        var columnIndex = this.ResolveToScrollColumnIndex(Columns.IndexOf(column));
        if (rowIndex < 0 || columnIndex < 0)
            return;

        var placed = manager.HasCurrentCell
            && manager.CurrentRowColumnIndex.RowIndex == rowIndex
            && manager.CurrentRowColumnIndex.ColumnIndex == columnIndex;
        if (!placed)
            MoveCurrentCell(new RowColumnIndex(rowIndex, columnIndex), false);

        if (!manager.HasCurrentCell
            || manager.CurrentRowColumnIndex.RowIndex != rowIndex
            || manager.CurrentRowColumnIndex.ColumnIndex != columnIndex)
            return;

        if (manager.CurrentCell is not { IsEditing: true } && !manager.BeginEdit())
            return;

        if (PropertyTypeHost.TryWrite(this, text))
        {
            manager.EndEdit(true);
            return;
        }

        var renderer = manager.CurrentCell?.Renderer;
        if (renderer is null)
            return;

        renderer.SetControlValue(text);
        manager.EndEdit(true);
    }

    private bool TryClipboard(out string text)
    {
        text = "";
        try
        {
            if (!Clipboard.ContainsText())
                return false;

            text = Clipboard.GetText() ?? "";
            return text.Length > 0;
        }
        catch (ExternalException)
        {
            return false;
        }
    }

    private bool TrySelectedCell(out object? row, out GridColumn? column)
    {
        row = null;
        column = null;
        var controller = SelectionController;
        if (controller?.SelectedCells is not null)
        {
            foreach (var cell in controller.SelectedCells)
            {
                if (cell is not GridCellInfo info || !info.IsDataRowCell || info.RowData is null)
                    continue;

                if (info.Column is not GridColumn gridColumn)
                    continue;

                row = info.RowData;
                column = gridColumn;
                return true;
            }
        }

        if (CurrentCellInfo is { IsDataRowCell: true, RowData: not null } current
            && current.Column is GridColumn currentColumn)
        {
            row = current.RowData;
            column = currentColumn;
            return true;
        }

        if (controller?.CurrentCellManager is not { HasCurrentCell: true } manager)
            return false;

        var record = this.GetRecordAtRowIndex(manager.CurrentRowColumnIndex.RowIndex);
        if (record is null || manager.CurrentCell?.GridColumn is not GridColumn mapped)
            return false;

        row = record;
        column = mapped;
        return true;
    }

    private static bool TryReadCell(object row, GridColumn column, out string text)
    {
        text = "";
        var property = MappedProperty(row, column);
        if (property is null || !property.CanRead)
            return false;

        text = property.GetValue(row)?.ToString() ?? "";
        return true;
    }

    private static System.Reflection.PropertyInfo? MappedProperty(object row, GridColumn column)
    {
        var name = column.MappingName ?? "";
        if (name.Length == 0)
            return null;

        var property = row.GetType().GetProperty(name);
        if (property is null || property.GetIndexParameters().Length > 0)
            return null;

        return property;
    }

    private sealed class LockRows : StyleSelector
    {
        private readonly PropertyGrid _grid;

        private readonly Style _developer;

        private readonly Style _custom;

        internal LockRows(PropertyGrid grid)
        {
            _grid = grid;
            _developer = Paint(false);
            _custom = Paint(true);
        }

        public override Style? SelectStyle(object item, DependencyObject container)
        {
            if (PropertyColumns.LockBrush(_grid.CustomLock, item) is null)
                return null;

            return _grid.CustomLock ? _custom : _developer;
        }

        private static Style Paint(bool custom)
        {
            var style = new Style(typeof(VirtualizingCellsControl));
            style.Setters.Add(new Setter(Control.BackgroundProperty, PropertyColumns.LockColor(custom)));
            style.Seal();
            return style;
        }
    }

    private sealed class GroupDrag : GridRowDragDropController
    {
        private readonly PropertyGrid _grid;

        internal GroupDrag(PropertyGrid grid)
        {
            _grid = grid;
        }

        protected override void ProcessOnDragOver(DragEventArgs args, RowColumnIndex rowColumnIndex)
        {
            var records = DragRecords(args);
            var position = GetDropPosition(args, rowColumnIndex, records);
            if (!_grid.CanDrop(args, records, rowColumnIndex, position))
            {
                CloseDragIndicators();
                if (DataGrid is not null)
                    DataGrid.AutoScroller.AutoScrolling = AutoScrollOrientation.None;

                args.Effects = DragDropEffects.None;
                args.Handled = true;
                return;
            }

            args.Effects = DragDropEffects.Move;
            base.ProcessOnDragOver(args, rowColumnIndex);
            _grid.ShowInsertionLine(rowColumnIndex, position);
        }

        protected override void ProcessOnDrop(DragEventArgs args, RowColumnIndex rowColumnIndex)
        {
            var records = DragRecords(args);
            var position = GetDropPosition(args, rowColumnIndex, records);
            var accept = records is not null && _grid.CanDrop(args, records, rowColumnIndex, position);
            CloseDragIndicators();
            CloseDraggablePopUp();
            if (DataGrid is not null)
                DataGrid.AutoScroller.AutoScrolling = AutoScrollOrientation.None;

            var stored = accept && _grid.Reorder(records!, rowColumnIndex, position);
            args.Effects = stored ? DragDropEffects.Move : DragDropEffects.None;
            args.Handled = true;
        }
    }

    private sealed class CellPaste : IGridCopyPaste
    {
        private readonly PropertyGrid _grid;

        internal CellPaste(PropertyGrid grid)
        {
            _grid = grid;
        }

        public void Copy()
        {
            _grid.CopyCell();
        }

        public void Cut()
        {
            Copy();
        }

        public void Paste()
        {
            if (!_grid.TryClipboard(out var text))
                return;

            _grid.ReplaceCell(text);
        }

        public void CopyRowsToClipboard(int startRecordIndex, int endRecordIndex)
        {
        }
    }
}

internal interface IComputedRow
{
    string Name { get; }

    string Formula { get; }

    string InputUnits { get; }

    string OutputUnits { get; }

    string Type { get; }

    int DecimalPlaces { get; }

    string Result { get; set; }
}
