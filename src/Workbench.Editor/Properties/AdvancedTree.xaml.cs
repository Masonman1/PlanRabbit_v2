using System.Collections.ObjectModel;
using Workbench.Data;
using Workbench.Domain;
using System.ComponentModel;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Syncfusion.Data;
using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.Grid.Helpers;

namespace Workbench.Editor;

public partial class AdvancedTree : UserControl
{
    private GeometryPrimitive.Target _target = GeometryPrimitive.Target.Empty;

    private string _folder = "";

    private PropertySurface _surface = PropertySurface.Instance;

    private IReadOnlyList<string> _groups = Array.Empty<string>();

    public AdvancedTree()
    {
        InitializeComponent();
        ListRowFormat.ApplyVisibleFace(LightbulbToggle);
        AdvancedGrid.CurrentCellValidating += CellValidating;
        AdvancedGrid.CellTapped += FormulaTap;
        AdvancedGrid.CommitOrder = StoreOrder;
        AdvancedGrid.SelectionChanged += (_, _) => RefreshCommands();
        RefreshCommands();
    }

    internal void Commit()
    {
        AdvancedGrid.SelectionController?.CurrentCellManager?.EndEdit(true);
    }

    internal void Show(
        ObservableCollection<AdvancedRow> rows,
        GeometryPrimitive.Target target,
        string? jobFolder,
        PropertySurface surface,
        IReadOnlyList<string> groups,
        bool customLock)
    {
        if (surface == PropertySurface.Instance)
            DropColumn("OnForm");

        _surface = surface;
        _groups = groups ?? Array.Empty<string>();
        _target = target;
        _folder = jobFolder ?? "";
        AdvancedGrid.CustomLock = customLock;
        AdvancedGrid.ItemsSource = rows;
        ApplyGroupOrder();
        AdvancedGrid.Compute(target, _folder, rows);
        ShowRows();
        RefreshCommands();
    }

    private void NewPropertyClick(object sender, RoutedEventArgs e)
    {
        Commit();
        if (AdvancedGrid.ItemsSource is not ObservableCollection<AdvancedRow> rows)
            return;

        if (!PropertyRowCommands.TryNew(
                Window.GetWindow(this),
                _surface,
                _groups,
                out var edited,
                PropertyColumns.ScaleFormula(rows)))
            return;

        if (Duplicate(rows, edited))
        {
            ShowMessage("The value was not saved.");
            return;
        }

        var group = _surface == PropertySurface.DefaultTool ? (edited.Group ?? "") : "";
        rows.Add(new AdvancedRow
        {
            Name = edited.Name ?? "",
            OriginName = "",
            Group = group,
            Type = edited.Type ?? "",
            OutputUnits = "",
            DecimalPlaces = edited.DecimalPlaces,
            Hidden = edited.Hidden,
            Lock = edited.Locked ? "True" : "False",
            Formula = "",
            InputUnits = "",
            AdvancedGroup = "",
            Lightbulb = "0",
            OnForm = false,
            OrderIndex = rows.Count
        });
        PropertyColumns.WriteScaleFormula(rows, edited.Units);
        AdvancedGrid.Compute(_target, _folder, rows);
        RefreshCommands();
    }

    private void EditPropertyClick(object sender, RoutedEventArgs e)
    {
        Commit();
        if (SelectedRow() is not AdvancedRow row)
            return;

        var command = CommandRow(row);
        var group = row.Group ?? "";
        var label = row.Name ?? "";
        if (!PropertyRowCommands.TryEdit(
                Window.GetWindow(this),
                _surface,
                command,
                row.Type ?? "",
                PropertyColumns.ScaleFormula(AdvancedGrid.ItemsSource as System.Collections.IEnumerable),
                row.DecimalPlaces,
                row.Hidden,
                out _,
                row.AdvancedGroup ?? "",
                edited => ShowEdited(row, group, label, edited)))
            return;

        RefreshCommands();
    }

    private void ShowEdited(AdvancedRow row, string group, string label, PropertyEdit edited)
    {
        if (!string.Equals(row.Group ?? "", group, StringComparison.Ordinal)
            || !string.Equals(row.Name ?? "", label, StringComparison.Ordinal))
            return;

        row.Type = edited.Type;
        row.DecimalPlaces = edited.DecimalPlaces;
        row.Hidden = edited.Hidden;
        row.Lock = edited.Locked ? "True" : "False";
        row.AdvancedGroup = edited.AdvancedGroup ?? "";
        PropertyColumns.WriteScaleFormula(AdvancedGrid.ItemsSource as System.Collections.IEnumerable, edited.Units);
        var items = AdvancedGrid.ItemsSource as IEnumerable<AdvancedRow>;
        AdvancedGrid.Compute(_target, _folder, items is null ? Array.Empty<AdvancedRow>() : items.ToList());
        PaintLock();
        AdvancedGrid.UpdateLayout();
        AdvancedGrid.Dispatcher.Invoke(static () => { }, DispatcherPriority.Render);
    }

    private void DeletePropertyClick(object sender, RoutedEventArgs e)
    {
        Commit();
        if (SelectedRow() is not AdvancedRow row)
            return;

        if (!PropertyRowCommands.AllowDelete(_surface, CommandRow(row)))
            return;

        if (AdvancedGrid.ItemsSource is not ObservableCollection<AdvancedRow> rows)
            return;

        if (!rows.Remove(row))
            return;

        AdvancedGrid.Compute(_target, _folder, rows);
        RefreshCommands();
    }

    private void RefreshCommands()
    {
        var command = CommandRow(SelectedRow());
        NewPropertyButton.IsEnabled = PropertyRowCommands.AllowNew(_surface);
        EditPropertyButton.IsEnabled = PropertyRowCommands.AllowEdit(_surface, command);
        DeletePropertyButton.IsEnabled = PropertyRowCommands.AllowDelete(_surface, command);
    }

    private AdvancedRow? SelectedRow()
    {
        if (AdvancedGrid.CurrentCellInfo is { IsDataRowCell: true, RowData: AdvancedRow current })
            return current;

        var manager = AdvancedGrid.SelectionController?.CurrentCellManager;
        if (manager is not { HasCurrentCell: true })
            return null;

        return AdvancedGrid.GetRecordAtRowIndex(manager.CurrentRowColumnIndex.RowIndex) as AdvancedRow;
    }

    private PropertyCommandRow CommandRow(AdvancedRow? row)
    {
        if (row is null)
            return new PropertyCommandRow();

        var label = row.Name ?? "";
        return new PropertyCommandRow
        {
            Group = row.Group ?? "",
            Name = label,
            Locked = string.Equals(row.Lock, "True", StringComparison.OrdinalIgnoreCase),
            Primitive = GeometryPrimitive.Is(label) || GeometryPrimitive.Is(row.OriginName),
            Selected = true
        };
    }

    private bool Duplicate(ObservableCollection<AdvancedRow> rows, PropertyEdit edited)
    {
        var label = edited.Name ?? "";
        var group = edited.Group ?? "";
        foreach (var row in rows)
        {
            if (string.Equals(row.Name ?? "", label, StringComparison.Ordinal))
                return true;

            if (_surface == PropertySurface.DefaultTool
                && string.Equals(row.Group ?? "", group, StringComparison.Ordinal)
                && string.Equals(row.Name ?? "", label, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private void DropColumn(string mappingName)
    {
        GridColumn? column = null;
        foreach (var item in AdvancedGrid.Columns)
        {
            if (item.MappingName == mappingName)
                column = item;
        }

        if (column is not null)
            AdvancedGrid.Columns.Remove(column);
    }

    private void LightbulbToggleChanged(object sender, RoutedEventArgs e)
    {
        Commit();
        ListRowFormat.ApplyVisibleFace(LightbulbToggle);
        ShowRows();
    }

    private void ShowHiddenToggleChanged(object sender, RoutedEventArgs e)
    {
        ShowRows();
    }

    private void ShowRows()
    {
        AdvancedGrid.ShowLit(LightbulbToggle.IsChecked == true, ShowHiddenToggle.IsChecked == true);
    }

    private void PaintLock()
    {
        AdvancedGrid.RefreshRows();
        ShowRows();
    }

    private void CellBegin(object sender, CurrentCellBeginEditEventArgs e)
    {
        var row = AdvancedGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as AdvancedRow;
        var column = e.Column?.MappingName ?? "";
        if (column == "OnForm")
            return;

        AdvancedGrid.Session.Clear();
        if (row is null || !PropertyColumns.CanEdit(column, PropertyColumns.IsLocked(row), GeometryPrimitive.Is(row.Name)))
        {
            e.Cancel = true;
            return;
        }

        AdvancedGrid.Session.Begin(
            row,
            column,
            ValueOf(row, column),
            row.Name ?? "",
            "",
            "",
            row.Group ?? "",
            CellEdit.Bag.None);
        if (column == "Formula" && ColorField.Matches(row.Type))
            PickFormula(e);
    }

    private void FormulaTap(object? sender, GridCellTappedEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        if ((e.Column?.MappingName ?? "") != "Formula")
            return;

        if (e.Record is not AdvancedRow row || !ColorField.Matches(row.Type))
            return;

        if (!PropertyColumns.CanEdit("Formula", PropertyColumns.IsLocked(row), GeometryPrimitive.Is(row.Name)))
            return;

        var index = e.RowColumnIndex;
        var manager = AdvancedGrid.SelectionController?.CurrentCellManager;
        if (manager is not null
            && (!manager.HasCurrentCell
                || manager.CurrentRowColumnIndex.RowIndex != index.RowIndex
                || manager.CurrentRowColumnIndex.ColumnIndex != index.ColumnIndex))
            AdvancedGrid.MoveCurrentCell(index, false);

        AdvancedGrid.Dispatcher.BeginInvoke(() =>
        {
            var current = AdvancedGrid.SelectionController?.CurrentCellManager;
            if (current is not { HasCurrentCell: true }
                || current.CurrentRowColumnIndex.RowIndex != index.RowIndex
                || current.CurrentRowColumnIndex.ColumnIndex != index.ColumnIndex
                || current.CurrentCell is { IsEditing: true })
                return;

            current.BeginEdit();
        }, DispatcherPriority.Normal);
    }

    private void PickFormula(CurrentCellBeginEditEventArgs e)
    {
        e.Cancel = true;
        var owner = Window.GetWindow(this);
        if (owner is not null && ColorField.TryPick(owner, AdvancedGrid.Session.Origin, out var hex))
        {
            AdvancedGrid.Session.Note(hex, "Formula");
            AdvancedGrid.Dispatcher.BeginInvoke(
                () => CellEnd(AdvancedGrid, new CurrentCellEndEditEventArgs(AdvancedGrid)),
                DispatcherPriority.Normal);
            return;
        }

        AdvancedGrid.Session.Clear();
    }

    private void CellValidating(object? sender, CurrentCellValidatingEventArgs e)
    {
        var column = e.Column?.MappingName ?? "";
        if (column == "Formula"
            && AdvancedGrid.Session.Row is AdvancedRow colorRow
            && ColorField.Matches(colorRow.Type)
            && AdvancedGrid.Session.Typed is not null)
            return;

        if (column == "Formula" && PropertyTypeHost.TryRead(AdvancedGrid, out var live))
        {
            AdvancedGrid.Session.Note(live, column);
            return;
        }

        if (column == "Formula")
            return;

        AdvancedGrid.Session.Note(e.NewValue?.ToString() ?? "", column);
    }

    private void CellEnd(object sender, CurrentCellEndEditEventArgs e)
    {
        try
        {
        var session = AdvancedGrid.Session;
        var row = session.Row as AdvancedRow
            ?? AdvancedGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as AdvancedRow;
        var column = session.Column;
        string? text;
        if (column == "Formula" && ColorField.Matches(row?.Type) && session.Typed is not null)
            text = session.Typed;
        else if (column == "Formula" && PropertyTypeHost.TryRead(AdvancedGrid, out var live))
            text = live;
        else
            text = session.Typed ?? (row is null ? null : ValueOf(row, column));
        var origin = session.Origin;
        var open = session.Open;
        var rowIndex = e.RowColumnIndex.RowIndex;
        if (row is not null && !ReferenceEquals(AdvancedGrid.GetRecordAtRowIndex(rowIndex), row))
        {
            var resolved = AdvancedGrid.ResolveToRowIndex(row);
            if (resolved >= 0)
                rowIndex = resolved;
        }
        session.Clear();
        if (!open || row is null || text is null || StoredColumn(column).Length == 0)
            return;

        if (column == "Name" || column == "Lock" || column == "Lightbulb")
            text = text.Trim();

        if (string.Equals(text, origin, StringComparison.Ordinal))
        {
            Assign(row, column, origin);
            AdvancedGrid.UpdateDataRow(rowIndex);
            AdvancedGrid.Compute(_target, _folder);
            return;
        }

        if (column is "InputUnits" or "OutputUnits")
        {
            if (!PropertyColumns.TryEditUnit(column, text, out var edit))
            {
                Restore(row, column, origin, rowIndex, "The value was not saved.");
                return;
            }

            if (column == "InputUnits")
                Assign(row, "InputUnits", edit.Input);

            if (edit.WroteOutput || column == "OutputUnits")
                Assign(row, "OutputUnits", edit.Output);

            AdvancedGrid.Compute(_target, _folder);
            AdvancedGrid.UpdateDataRow(rowIndex);
            return;
        }

        if (GeometryPrimitive.Is(row.Name) || !TryFill(column, text, out var filled))
        {
            Restore(row, column, origin, rowIndex, "The value was not saved.");
            return;
        }

        Assign(row, column, filled);
        AdvancedGrid.Compute(_target, _folder);
        AdvancedGrid.UpdateDataRow(rowIndex);
        if (column == "Lock")
            PaintLock();
        }
        finally
        {
            RefreshCommands();
        }
    }

    private bool StoreOrder(IReadOnlyList<object> order)
    {
        if (AdvancedGrid.ItemsSource is not ObservableCollection<AdvancedRow> rows)
            return false;

        var next = new List<AdvancedRow>();
        var index = 0;
        foreach (var entry in order)
        {
            if (entry is not AdvancedRow row)
                continue;

            if (!GeometryPrimitive.Is(row.Name))
                row.OrderIndex = index;

            next.Add(row);
            index++;
        }

        if (next.Count == 0)
            return false;

        for (var i = 0; i < next.Count; i++)
        {
            var current = rows.IndexOf(next[i]);
            if (current < 0)
                return false;

            if (current != i)
                rows.Move(current, i);
        }

        AdvancedGrid.Compute(_target, _folder, rows);
        return true;
    }

    private void Restore(AdvancedRow row, string column, string origin, int rowIndex, string message)
    {
        Assign(row, column, origin);
        AdvancedGrid.UpdateDataRow(rowIndex);
        AdvancedGrid.Compute(_target, _folder);
        ShowMessage(message);
    }

    private void ShowMessage(string message)
    {
        var owner = Window.GetWindow(this);
        if (owner is null)
            MessageBox.Show(message, "Advanced", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            MessageBox.Show(owner, message, "Advanced", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private static bool TryFill(string column, string text, out string filled)
    {
        filled = text ?? "";
        switch (column)
        {
            case "Name":
                filled = filled.Trim();
                return filled.Length > 0;
            case "Formula":
            case "AdvancedGroup":
                return true;
            case "Lock":
                if (string.Equals(filled, "True", StringComparison.OrdinalIgnoreCase))
                {
                    filled = "True";
                    return true;
                }

                if (string.Equals(filled, "False", StringComparison.OrdinalIgnoreCase))
                {
                    filled = "False";
                    return true;
                }

                return false;
            case "Lightbulb":
                if (!int.TryParse(filled, NumberStyles.Integer, CultureInfo.InvariantCulture, out var input))
                    return false;

                filled = input.ToString(CultureInfo.InvariantCulture);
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
            case "Formula":
            case "InputUnits":
            case "OutputUnits":
            case "Lock":
            case "Lightbulb":
            case "AdvancedGroup":
                return column;
            default:
                return "";
        }
    }

    private static string ValueOf(AdvancedRow row, string column)
    {
        switch (column)
        {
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

    private static void Assign(AdvancedRow row, string column, string value)
    {
        switch (column)
        {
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

    private void ApplyGroupOrder()
    {
        IReadOnlyList<AdvancedGroupRecord> order;
        try
        {
            order = new AppCatalog().ReadAdvancedGroups();
        }
        catch (Exception error) when (GroupOrderFault(error))
        {
            ShowMessage("The value was not saved.");
            return;
        }

        GroupColumnDescription? description = null;
        foreach (var column in AdvancedGrid.GroupColumnDescriptions)
        {
            if (string.Equals(column.ColumnName, "AdvancedGroup", StringComparison.Ordinal))
            {
                description = column;
                break;
            }
        }

        if (description is null)
            return;

        description.Comparer = new GroupOrder(order);
        var index = AdvancedGrid.GroupColumnDescriptions.IndexOf(description);
        if (index >= 0)
        {
            AdvancedGrid.GroupColumnDescriptions.RemoveAt(index);
            AdvancedGrid.GroupColumnDescriptions.Insert(index, description);
        }

        if (AdvancedGrid.View is CollectionViewAdv view)
            view.Refresh();
    }

    private static bool GroupOrderFault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
    }

    private sealed class GroupOrder : IComparer<object>
    {
        private readonly Dictionary<string, int> _index;

        internal GroupOrder(IReadOnlyList<AdvancedGroupRecord> rows)
        {
            _index = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var row in rows)
                _index[row.Name ?? ""] = row.SortOrder;
        }

        public int Compare(object? left, object? right)
        {
            var leftKnown = _index.TryGetValue(Key(left), out var leftIndex);
            var rightKnown = _index.TryGetValue(Key(right), out var rightIndex);
            if (leftKnown && rightKnown)
                return leftIndex.CompareTo(rightIndex);

            if (leftKnown)
                return -1;

            if (rightKnown)
                return 1;

            return string.CompareOrdinal(Key(left), Key(right));
        }

        private static string Key(object? value)
        {
            if (value is Group group)
                return group.Key?.ToString() ?? "";

            return value?.ToString() ?? "";
        }
    }

    internal sealed class AdvancedRow : IComputedRow, IPropertyFlag, IScaleRow, INotifyPropertyChanged
    {
        private string _name = "";

        private string _formula = "";

        private string _inputUnits = "";

        private string _scaleFormula = "";

        private string _result = "";

        private string _outputUnits = "";

        private string _lock = "";

        private string _lightbulb = "";

        private string _advancedGroup = "";

        private string _group = "";

        public event PropertyChangedEventHandler? PropertyChanged;

        bool IPropertyFlag.RowLocked =>
            string.Equals(Lock, "True", StringComparison.OrdinalIgnoreCase);

        bool IPropertyFlag.RowLit => PropertyColumns.Lit(Lightbulb);

        bool IPropertyFlag.RowHidden => Hidden != 0;

        string IScaleRow.ScaleFormula
        {
            get => _scaleFormula;
            set
            {
                var text = value ?? "";
                if (string.Equals(_scaleFormula, text, StringComparison.Ordinal))
                    return;

                _scaleFormula = text;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(InputUnits)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(OutputUnits)));
            }
        }

        public string OriginName { get; set; } = "";

        public int OrderIndex { get; set; }

        public int FormOrder { get; set; }

        public string FormWidth { get; set; } = "";

        public string FormHeight { get; set; } = "";

        public string FormX { get; set; } = "";

        public string FormY { get; set; } = "";

        public string FormLabelGap { get; set; } = "";

        public string FormLeadingGap { get; set; } = "";

        public string ValueType { get; set; } = "";

        private string _type = "";

        public int DecimalPlaces { get; set; }

        public int Hidden { get; set; }

        internal string StoredInputUnits => _inputUnits;

        internal string StoredOutputUnits => _outputUnits;

        internal void KeepUnits(string? input, string? output)
        {
            Set(ref _inputUnits, input ?? "", nameof(InputUnits));
            Set(ref _outputUnits, output ?? "", nameof(OutputUnits));
        }

        private bool _onForm;

        public bool OnForm
        {
            get => _onForm;
            set
            {
                if (_onForm == value)
                    return;

                _onForm = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(OnForm)));
            }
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
            get => PropertyColumns.EffectiveUnit(_inputUnits, _scaleFormula);
            set => Set(ref _inputUnits, PropertyColumns.StoreUnit(_inputUnits, value, _scaleFormula), nameof(InputUnits));
        }

        public string Result
        {
            get => _result;
            set => Set(ref _result, value, nameof(Result));
        }

        public string OutputUnits
        {
            get => PropertyColumns.EffectiveUnit(_outputUnits, _scaleFormula);
            set => Set(ref _outputUnits, PropertyColumns.StoreUnit(_outputUnits, value, _scaleFormula), nameof(OutputUnits));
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

        public string Group
        {
            get => _group;
            set => Set(ref _group, value, nameof(Group));
        }

        public string Type
        {
            get => _type;
            set => Set(ref _type, value, nameof(Type));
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
