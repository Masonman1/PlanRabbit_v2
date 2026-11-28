using System.Collections;
using System.Collections.ObjectModel;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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

    private List<object>? _copied;

    public PropertyGrid()
    {
        AllowResizingColumns = true;
        AllowDraggingRows = true;
        AllowDrop = true;
        RowDropIndicatorMode = DropIndicatorMode.Line;
        RowDragDropController = new GroupDrag(this);
        GridCopyPaste = new RowPaste(this);
        AlternatingRowStyle = AlternateRows();
        var menu = new ContextMenu();
        menu.Opened += ShowColumns;
        HeaderContextMenu = menu;
        Loaded += ApplyWidths;
        ResizingColumns += ColumnResized;
    }

    internal Dictionary<string, string> Compute(IEnumerable? rows = null)
    {
        var source = rows ?? (ItemsSource as IEnumerable);
        var list = new List<IComputedRow>();
        var items = new List<(string? Name, string? Formula)>();
        if (source is not null)
        {
            foreach (var entry in source)
            {
                if (entry is not IComputedRow row)
                    continue;

                list.Add(row);
                items.Add((row.Name, row.Formula));
            }
        }

        var refresh = ReferenceEquals(source, ItemsSource);
        var results = FormulaMath.Results(items);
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
        string stored;
        try
        {
            stored = new AppPreference().Read(StorageKey()).Value ?? "";
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            return;
        }
        catch (Exception error) when (StoreFault(error))
        {
            return;
        }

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
    }

    private void ApplyLine(string line)
    {
        if (!TryRead(line, out var name, out var width, out var hidden))
            return;

        var column = FindColumn(name);
        if (column is null)
            return;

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

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = StorageKey(),
                Value = text
            });
            _saved = text;
        }
        catch (Exception error) when (StoreFault(error))
        {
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

    private static bool StoreFault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
    }

    private bool CanDrop(
        DragEventArgs args,
        ObservableCollection<object>? records,
        RowColumnIndex index,
        DropPosition position)
    {
        if (records is null || records.Count == 0 || position == DropPosition.None)
            return false;

        if (args.Data.GetDataPresent("SourceDataGrid")
            && !ReferenceEquals(args.Data.GetData("SourceDataGrid"), this))
            return false;

        var target = this.GetRecordAtRowIndex(index.RowIndex);
        if (target is null)
            return false;

        foreach (var record in records)
        {
            if (record is null || !SameGroup(record, target))
                return false;
        }

        return true;
    }

    private void Reorder(ObservableCollection<object> records, RowColumnIndex index, DropPosition position)
    {
        if (ItemsSource is not IList list || list.IsReadOnly || list.IsFixedSize)
            return;

        var target = this.GetRecordAtRowIndex(index.RowIndex);
        if (target is null)
            return;

        foreach (var record in records)
        {
            if (record is null || ReferenceEquals(record, target))
                continue;

            var from = list.IndexOf(record);
            var to = list.IndexOf(target);
            if (from < 0 || to < 0)
                continue;

            if (position == DropPosition.DropBelow || position == DropPosition.DropHere)
                to++;

            if (from < to)
                to--;

            if (from == to)
                continue;

            list.RemoveAt(from);
            list.Insert(to, record);
            if (position == DropPosition.DropBelow || position == DropPosition.DropHere)
                target = record;
        }

        View?.Refresh();
    }

    private void ShowInsertionLine()
    {
        if (RowGenerator?.Items is null)
            return;

        foreach (var row in RowGenerator.Items)
        {
            if (row?.Element is not DependencyObject element)
                continue;

            var line = FindDragLine(element);
            if (line is null || line.Visibility != Visibility.Visible)
                continue;

            line.BorderThickness = new Thickness(0);
            line.Background = SystemColors.WindowTextBrush;
            line.Height = 3;
            line.VerticalAlignment = VerticalAlignment.Bottom;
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

    private List<object>? CopiedRows()
    {
        var records = SelectedRecords();
        if (records.Count == 0)
            return null;

        var copies = new List<object>();
        foreach (var record in records)
        {
            var copy = CloneRow(record);
            if (copy is not null)
                copies.Add(copy);
        }

        if (copies.Count == 0)
            return null;

        return copies;
    }

    private List<object>? CopiedSpan(int start, int end)
    {
        if (ItemsSource is not IList list || list.Count == 0)
            return null;

        if (start > end)
        {
            var swap = start;
            start = end;
            end = swap;
        }

        if (start < 0)
            start = 0;

        if (end >= list.Count)
            end = list.Count - 1;

        var copies = new List<object>();
        for (var i = start; i <= end; i++)
        {
            if (list[i] is not { } record)
                continue;

            var copy = CloneRow(record);
            if (copy is not null)
                copies.Add(copy);
        }

        if (copies.Count == 0)
            return null;

        return copies;
    }

    private void PasteRows(IReadOnlyList<object>? rows)
    {
        if (rows is null || rows.Count == 0)
            return;

        if (ItemsSource is not IList list || list.IsReadOnly || list.IsFixedSize)
            return;

        var target = InsertionRecord();
        if (target is null)
            return;

        var index = list.IndexOf(target);
        if (index < 0)
            return;

        index++;
        var inserted = false;
        foreach (var row in rows)
        {
            if (row.GetType() != target.GetType())
                continue;

            var copy = CloneRow(row);
            if (copy is null)
                continue;

            ApplyGroup(copy, target);
            list.Insert(index, copy);
            index++;
            inserted = true;
        }

        if (!inserted)
            return;

        View?.Refresh();
    }

    private List<object> SelectedRecords()
    {
        var records = new List<object>();
        if (ItemsSource is not IList list)
            return records;

        var controller = SelectionController;
        if (controller?.SelectedRows is not null)
        {
            foreach (var row in controller.SelectedRows)
            {
                if (row is not GridRowInfo info || !info.IsDataRow)
                    continue;

                AddRecord(records, list, info.RowData);
            }
        }

        if (controller?.SelectedCells is not null)
        {
            foreach (var cell in controller.SelectedCells)
            {
                if (cell is not GridCellInfo info || !info.IsDataRowCell)
                    continue;

                AddRecord(records, list, info.RowData);
            }
        }

        AddRecord(records, list, SelectedItem);
        AddRecord(records, list, CurrentItem);
        records.Sort((left, right) => list.IndexOf(left).CompareTo(list.IndexOf(right)));
        return records;
    }

    private object? InsertionRecord()
    {
        if (ItemsSource is not IList list)
            return null;

        var manager = SelectionController?.CurrentCellManager;
        if (manager is { HasCurrentCell: true })
        {
            var record = this.GetRecordAtRowIndex(manager.CurrentRowColumnIndex.RowIndex);
            if (record is not null && list.Contains(record))
                return record;
        }

        if (CurrentItem is not null && list.Contains(CurrentItem))
            return CurrentItem;

        if (SelectedItem is not null && list.Contains(SelectedItem))
            return SelectedItem;

        return null;
    }

    private void ApplyGroup(object copy, object target)
    {
        foreach (var column in GroupColumnDescriptions)
        {
            var name = column.ColumnName ?? "";
            if (name.Length == 0)
                continue;

            var property = copy.GetType().GetProperty(name);
            if (property is null || !property.CanWrite || property.GetIndexParameters().Length > 0)
                continue;

            var value = target.GetType().GetProperty(name)?.GetValue(target);
            if (value is not null && !property.PropertyType.IsInstanceOfType(value))
                continue;

            property.SetValue(copy, value);
        }
    }

    private static void AddRecord(List<object> records, IList list, object? row)
    {
        if (row is null || !list.Contains(row) || records.Contains(row))
            return;

        records.Add(row);
    }

    private static object? CloneRow(object row)
    {
        var type = row.GetType();
        var ctor = type.GetConstructor(Type.EmptyTypes);
        if (ctor is null)
            return null;

        var copy = ctor.Invoke(null);
        foreach (var property in type.GetProperties())
        {
            if (!property.CanRead || !property.CanWrite || property.GetIndexParameters().Length > 0)
                continue;

            property.SetValue(copy, property.GetValue(row));
        }

        return copy;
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
            _grid.ShowInsertionLine();
        }

        protected override void ProcessOnDrop(DragEventArgs args, RowColumnIndex rowColumnIndex)
        {
            var records = DragRecords(args);
            var position = GetDropPosition(args, rowColumnIndex, records);
            if (records is not null && _grid.CanDrop(args, records, rowColumnIndex, position))
                _grid.Reorder(records, rowColumnIndex, position);

            CloseDragIndicators();
            CloseDraggablePopUp();
            if (DataGrid is not null)
                DataGrid.AutoScroller.AutoScrolling = AutoScrollOrientation.None;

            args.Effects = DragDropEffects.None;
            args.Handled = true;
        }
    }

    private sealed class RowPaste : IGridCopyPaste
    {
        private readonly PropertyGrid _grid;

        internal RowPaste(PropertyGrid grid)
        {
            _grid = grid;
        }

        public void Copy()
        {
            var rows = _grid.CopiedRows();
            if (rows is not null)
                _grid._copied = rows;
        }

        public void Cut()
        {
            Copy();
        }

        public void Paste()
        {
            _grid.PasteRows(_grid._copied);
        }

        public void CopyRowsToClipboard(int startRecordIndex, int endRecordIndex)
        {
            var rows = _grid.CopiedSpan(startRecordIndex, endRecordIndex);
            if (rows is not null)
                _grid._copied = rows;
        }
    }
}

internal interface IComputedRow
{
    string Name { get; }

    string Formula { get; }

    string Result { get; set; }
}
