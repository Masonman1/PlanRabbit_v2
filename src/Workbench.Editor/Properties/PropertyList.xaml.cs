using System.Collections;
using System.Collections.ObjectModel;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Syncfusion.Data;
using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.Grid.Helpers;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public enum PropertyListCommit
{
    Draft,
    Definition
}

public partial class PropertyList : UserControl
{
    private readonly Dictionary<string, PropertyHold> _draft = new(StringComparer.Ordinal);

    private readonly HashSet<string> _unheld = new(StringComparer.Ordinal);

    private GeometryPrimitive.Target _target = GeometryPrimitive.Target.Empty;

    private string _folder = "";

    private string _gridName = "";

    private PropertySurface _surface = PropertySurface.Instance;

    private PropertyListCommit _commit = PropertyListCommit.Draft;

    private IReadOnlyList<string> _groups = Array.Empty<string>();

    private Func<string, PropertyValue, bool>? _note;

    private bool _push;

    private bool _loaded;

    private bool _columns;

    public PropertyList()
    {
        InitializeComponent();
        ListRowFormat.ApplyVisibleFace(LightbulbToggle);
        Grid.CurrentCellBeginEdit += CellBegin;
        Grid.CurrentCellEndEdit += CellEnd;
        Grid.CurrentCellValidating += CellValidating;
        Grid.CellTapped += FormulaTap;
        Grid.CommitOrder = StoreOrder;
        Grid.SelectionChanged += (_, _) => RefreshCommands();
        RefreshCommands();
    }

    public string GridName
    {
        get => _gridName;
        set
        {
            _gridName = value ?? "";
            Grid.Name = _gridName;
        }
    }

    public PropertyListCommit CommitMode
    {
        get => _commit;
        set
        {
            _commit = value;
            if (value == PropertyListCommit.Definition)
                _surface = PropertySurface.Developer;

            BuildColumns();
            RefreshCommands();
        }
    }

    public bool Push
    {
        get => _push;
        set
        {
            _push = value;
            var visibility = value ? Visibility.Visible : Visibility.Collapsed;
            PushPropertyButton.Visibility = visibility;
            PushGroupButton.Visibility = visibility;
        }
    }

    internal void Commit()
    {
        Grid.SelectionController?.CurrentCellManager?.EndEdit(true);
    }

    internal void ShowDraft(
        IReadOnlyList<AdvancedTree.AdvancedKey> keys,
        ObservableCollection<AdvancedTree.AdvancedRow> rows,
        GeometryPrimitive.Target target,
        string? jobFolder,
        PropertySurface surface,
        IReadOnlyList<string> groups,
        bool customLock,
        Func<string, PropertyValue, bool>? note)
    {
        if (surface == PropertySurface.Instance)
            DropColumn("OnForm");

        _note = note;
        _surface = surface;
        _groups = groups ?? Array.Empty<string>();
        _target = target;
        _folder = jobFolder ?? "";
        Grid.CustomLock = customLock;
        if (!_loaded)
        {
            LoadDraft(keys, rows);
            _loaded = true;
        }

        Grid.ItemsSource = rows;
        ApplyGroupOrder();
        Grid.Compute(target, _folder, rows);
        ShowRows();
        RefreshCommands();
    }

    internal void ShowDefinition()
    {
        _surface = PropertySurface.Developer;
        _target = GeometryPrimitive.Target.Catalog;
        _folder = "";
        _groups = AppCatalog.KnownGroups;
        LoadDefinition();
    }

    internal void WriteInstance()
    {
        if (_unheld.Count == 0)
            return;

        var store = new PropertyStore();
        foreach (var key in _unheld)
        {
            if (AdvancedTree.AdvancedRow.Held(key) || !_draft.TryGetValue(key, out var draft))
                continue;

            if (draft.Target.Level != PropertyLevel.Instance)
                continue;

            if (store.WriteInstance(draft.Target, key, draft.Value) != 1)
                throw new InvalidOperationException("The value was not saved.");
        }
    }

    private void LoadDraft(IReadOnlyList<AdvancedTree.AdvancedKey>? keys, ObservableCollection<AdvancedTree.AdvancedRow> rows)
    {
        if (keys is null)
            return;

        var store = new PropertyStore();
        foreach (var call in keys)
        {
            if (call.Key.Length == 0)
                continue;

            var row = Find(rows, call.Key);
            if (row is null)
                continue;

            while (true)
            {
                try
                {
                    var stored = store.Read(call.Target, call.Key);
                    if (stored is null)
                        break;

                    ApplyDraft(row, call.Target, stored);
                    _draft[call.Key] = new PropertyHold(call.Target, PropertyRowValue.From(stored, row));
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
    }

    private void LoadDefinition()
    {
        var rows = new ObservableCollection<AdvancedTree.AdvancedRow>();
        var store = new PropertyStore();
        foreach (var call in store.DefinitionKeys())
        {
            var stored = store.Read(call.Target, call.Key);
            if (stored is null)
                continue;

            var row = new AdvancedTree.AdvancedRow();
            ApplyDefinition(row, call.Target, stored);
            rows.Add(row);
        }

        Grid.Compute(_target, _folder, rows);
        Grid.ItemsSource = rows;
        ShowRows();
        RefreshCommands();
    }

    private static void ApplyDraft(AdvancedTree.AdvancedRow row, PropertyTarget target, PropertyValue stored)
    {
        var keepLayout = target.Level == PropertyLevel.Instance || row.LayoutDiffers(stored);
        row.KeepUnits(stored.InputUnits, stored.Units);
        row.Lock = stored.Locked ? "True" : "False";
        row.Lightbulb = stored.Input.ToString(CultureInfo.InvariantCulture);
        row.AdvancedGroup = stored.AdvancedGroup ?? "";
        row.OrderIndex = stored.OrderIndex;
        row.Type = stored.Type ?? "";
        row.DecimalPlaces = stored.DecimalPlaces;
        row.Hidden = stored.Hidden;
        if ((stored.ValueType ?? "").Length > 0)
            row.ValueType = stored.ValueType ?? "";

        if (keepLayout)
            return;

        row.OnForm = stored.OnForm != 0;
        row.FormOrder = stored.FormOrder;
        row.FormWidth = stored.FormWidth ?? "";
        row.FormHeight = stored.FormHeight ?? "";
        row.FormX = stored.FormX ?? "";
        row.FormY = stored.FormY ?? "";
        row.FormLabelGap = stored.FormLabelGap ?? "";
        row.FormLeadingGap = stored.FormLeadingGap ?? "";
    }

    private static void ApplyDefinition(AdvancedTree.AdvancedRow row, PropertyTarget target, PropertyValue stored)
    {
        row.Group = target.Id ?? "";
        row.Name = stored.Name ?? "";
        row.OriginName = stored.Name ?? "";
        row.Formula = stored.Formula ?? "";
        row.KeepUnits(stored.InputUnits, stored.Units);
        row.Lock = stored.Locked ? "True" : "False";
        row.Lightbulb = stored.Input.ToString(CultureInfo.InvariantCulture);
        row.AdvancedGroup = stored.AdvancedGroup ?? "";
        row.Type = stored.Type ?? "";
        row.DecimalPlaces = stored.DecimalPlaces;
        row.Hidden = stored.Hidden;
    }

    private void NoteRow(AdvancedTree.AdvancedRow row)
    {
        var key = row.Key();
        if (key.Length == 0 || AdvancedTree.AdvancedRow.Held(key) || !_draft.TryGetValue(key, out var draft))
            return;

        draft.Value = PropertyRowValue.From(draft.Value, row);
        if (draft.Target.Level != PropertyLevel.Instance)
            return;

        if (_note is null || !_note(key, draft.Value))
            _unheld.Add(key);
    }

    private void NoteScale(IEnumerable? rows)
    {
        if (rows is null)
            return;

        foreach (var entry in rows)
        {
            if (entry is not AdvancedTree.AdvancedRow row || !PropertyColumns.IsScale(row.Name))
                continue;

            NoteRow(row);
            return;
        }
    }

    private void NewPropertyClick(object sender, RoutedEventArgs e)
    {
        Commit();
        if (_commit == PropertyListCommit.Definition)
            NewDefinition();
        else
            NewDraft();
    }

    private void EditPropertyClick(object sender, RoutedEventArgs e)
    {
        Commit();
        if (SelectedRow() is not AdvancedTree.AdvancedRow row)
            return;

        if (_commit == PropertyListCommit.Definition)
            EditDefinition(row);
        else
            EditDraft(row);
    }

    private void DeletePropertyClick(object sender, RoutedEventArgs e)
    {
        Commit();
        if (SelectedRow() is not AdvancedTree.AdvancedRow row)
            return;

        if (_commit == PropertyListCommit.Definition)
            DeleteDefinition(row);
        else
            DeleteDraft(row);
    }

    private void NewDraft()
    {
        if (Grid.ItemsSource is not ObservableCollection<AdvancedTree.AdvancedRow> rows)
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
        rows.Add(new AdvancedTree.AdvancedRow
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
        NoteScale(rows);
        Grid.Compute(_target, _folder, rows);
        RefreshCommands();
    }

    private void EditDraft(AdvancedTree.AdvancedRow row)
    {
        var command = CommandRow(row);
        var group = row.Group ?? "";
        var label = row.Name ?? "";
        if (!PropertyRowCommands.TryEdit(
                Window.GetWindow(this),
                _surface,
                command,
                row.Type ?? "",
                PropertyColumns.ScaleFormula(Grid.ItemsSource as IEnumerable),
                row.DecimalPlaces,
                row.Hidden,
                out _,
                row.AdvancedGroup ?? "",
                edited => ShowEdited(row, group, label, edited)))
            return;

        RefreshCommands();
    }

    private void ShowEdited(AdvancedTree.AdvancedRow row, string group, string label, PropertyEdit edited)
    {
        if (!string.Equals(row.Group ?? "", group, StringComparison.Ordinal)
            || !string.Equals(row.Name ?? "", label, StringComparison.Ordinal))
            return;

        row.Type = edited.Type;
        row.DecimalPlaces = edited.DecimalPlaces;
        row.Hidden = edited.Hidden;
        row.Lock = edited.Locked ? "True" : "False";
        row.AdvancedGroup = edited.AdvancedGroup ?? "";
        PropertyColumns.WriteScaleFormula(Grid.ItemsSource as IEnumerable, edited.Units);
        NoteRow(row);
        NoteScale(Grid.ItemsSource as IEnumerable);
        var items = Grid.ItemsSource as IEnumerable<AdvancedTree.AdvancedRow>;
        Grid.Compute(_target, _folder, items is null ? Array.Empty<AdvancedTree.AdvancedRow>() : items.ToList());
        PaintLock();
        Grid.UpdateLayout();
        Grid.Dispatcher.Invoke(static () => { }, DispatcherPriority.Render);
    }

    private void DeleteDraft(AdvancedTree.AdvancedRow row)
    {
        if (!PropertyRowCommands.AllowDelete(_surface, CommandRow(row)))
            return;

        if (Grid.ItemsSource is not ObservableCollection<AdvancedTree.AdvancedRow> rows)
            return;

        var key = row.Key();
        if (!rows.Remove(row))
            return;

        if (key.Length > 0)
        {
            _draft.Remove(key);
            _unheld.Remove(key);
        }

        Grid.Compute(_target, _folder, rows);
        RefreshCommands();
    }

    private void NewDefinition()
    {
        if (!PropertyRowCommands.TryNew(
                Window.GetWindow(this),
                PropertySurface.Developer,
                AppCatalog.KnownGroups,
                out var edited,
                PropertyColumns.ScaleFormula(Grid.ItemsSource as IEnumerable)))
            return;

        var group = edited.Group ?? "";
        var label = (edited.Name ?? "").Trim();
        var type = edited.Type ?? "";
        var target = Definition(group);
        var store = new PropertyStore();
        int written;
        while (true)
        {
            try
            {
                if (label.Length == 0
                    || !AppCatalog.IsKnownGroup(group)
                    || GeometryPrimitive.Is(label)
                    || !AppCatalog.AcceptsType(type)
                    || store.Read(target, label) is not null)
                    written = 0;
                else
                    written = store.WriteDefinition(target, label, NewValue(edited, label, type, NextOrder()));

                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                var choice = ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel);
                LoadDefinition();
                if (choice == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error)
            {
                LoadDefinition();
                ShowMessage(SavedMessage(error));
                return;
            }
        }

        if (written == 1 && !WriteScale(store, edited.Units))
        {
            LoadDefinition();
            ShowMessage("The value was not saved.");
            return;
        }

        LoadDefinition();
        if (written != 1)
            ShowMessage("The value was not saved.");
    }

    private void EditDefinition(AdvancedTree.AdvancedRow row)
    {
        var group = row.Group ?? "";
        var label = row.OriginName ?? "";
        var command = CommandRow(row);
        if (!PropertyRowCommands.TryEdit(
                Window.GetWindow(this),
                PropertySurface.Developer,
                command,
                row.Type ?? "",
                PropertyColumns.ScaleFormula(Grid.ItemsSource as IEnumerable),
                row.DecimalPlaces,
                row.Hidden,
                out var edited))
            return;

        if (!string.Equals(row.Group ?? "", group, StringComparison.Ordinal)
            || !string.Equals(row.OriginName ?? "", label, StringComparison.Ordinal))
            return;

        SaveEdit(row, group, label, edited);
        RefreshCommands();
    }

    private void DeleteDefinition(AdvancedTree.AdvancedRow row)
    {
        if (!PropertyRowCommands.AllowDelete(PropertySurface.Developer, CommandRow(row)))
            return;

        var group = row.Group ?? "";
        var label = row.OriginName ?? "";
        var store = new PropertyStore();
        int written;
        while (true)
        {
            try
            {
                written = store.DeleteDefinition(Definition(group), label);
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                var choice = ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel);
                LoadDefinition();
                if (choice == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error)
            {
                LoadDefinition();
                ShowMessage(SavedMessage(error));
                return;
            }
        }

        LoadDefinition();
        if (written != 1)
            ShowMessage("The value was not saved.");
    }

    private void PushPropertyClick(object sender, RoutedEventArgs e)
    {
        PushSelected(false);
    }

    private void PushGroupClick(object sender, RoutedEventArgs e)
    {
        PushSelected(true);
    }

    private void PushSelected(bool group)
    {
        Commit();
        if (SelectedRow() is not AdvancedTree.AdvancedRow row || !CanPush(row))
            return;

        var source = Definition(row.Group ?? "");
        var key = group ? "" : StoredName(row);
        var store = new PropertyStore();
        while (true)
        {
            try
            {
                var destinations = store.MatchingTemplates(source);
                if (destinations.Count == 0)
                {
                    ShowMessage("The value was not saved.");
                    return;
                }

                foreach (var destination in destinations)
                {
                    if (store.Push(source, key, destination) == 0)
                    {
                        ShowMessage("The value was not saved.");
                        return;
                    }
                }

                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error)
            {
                ShowMessage(SavedMessage(error));
                break;
            }
        }
    }

    private void RefreshCommands()
    {
        var row = SelectedRow();
        var command = CommandRow(row);
        NewPropertyButton.IsEnabled = PropertyRowCommands.AllowNew(_surface);
        EditPropertyButton.IsEnabled = PropertyRowCommands.AllowEdit(_surface, command);
        DeletePropertyButton.IsEnabled = PropertyRowCommands.AllowDelete(_surface, command);
        if (!_push)
            return;

        var canPush = CanPush(row);
        PushPropertyButton.IsEnabled = canPush;
        PushGroupButton.IsEnabled = canPush;
    }

    private static bool CanPush(AdvancedTree.AdvancedRow? row)
    {
        if (row is null)
            return false;

        return (row.Group ?? "").Length > 0 && StoredName(row).Length > 0;
    }

    private static string StoredName(AdvancedTree.AdvancedRow row)
    {
        var label = row.OriginName ?? "";
        if (label.Length == 0)
            label = row.Name ?? "";

        return label;
    }

    private AdvancedTree.AdvancedRow? SelectedRow()
    {
        if (Grid.CurrentCellInfo is { IsDataRowCell: true, RowData: AdvancedTree.AdvancedRow current })
            return current;

        var manager = Grid.SelectionController?.CurrentCellManager;
        if (manager is not { HasCurrentCell: true })
            return null;

        return Grid.GetRecordAtRowIndex(manager.CurrentRowColumnIndex.RowIndex) as AdvancedTree.AdvancedRow;
    }

    private PropertyCommandRow CommandRow(AdvancedTree.AdvancedRow? row)
    {
        if (row is null)
            return new PropertyCommandRow();

        if (_commit == PropertyListCommit.Definition)
        {
            var stored = row.OriginName ?? "";
            return new PropertyCommandRow
            {
                Group = row.Group ?? "",
                Name = stored,
                Locked = string.Equals(row.Lock, "True", StringComparison.OrdinalIgnoreCase),
                Primitive = GeometryPrimitive.Is(row.Name) || GeometryPrimitive.Is(stored),
                Selected = true
            };
        }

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

    private bool Duplicate(ObservableCollection<AdvancedTree.AdvancedRow> rows, PropertyEdit edited)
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
        foreach (var item in Grid.Columns)
        {
            if (item.MappingName == mappingName)
                column = item;
        }

        if (column is not null)
            Grid.Columns.Remove(column);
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
        Grid.ShowLit(LightbulbToggle.IsChecked == true, ShowHiddenToggle.IsChecked == true);
    }

    private void PaintLock()
    {
        Grid.RefreshRows();
        ShowRows();
    }

    private void CellBegin(object? sender, CurrentCellBeginEditEventArgs e)
    {
        var row = Grid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as AdvancedTree.AdvancedRow;
        var column = e.Column?.MappingName ?? "";
        if (column == "OnForm")
            return;

        Grid.Session.Clear();
        if (row is null || !PropertyColumns.CanEdit(column, PropertyColumns.IsLocked(row), GeometryPrimitive.Is(row.Name)))
        {
            e.Cancel = true;
            return;
        }

        Grid.Session.Begin(
            row,
            column,
            ValueOf(row, column),
            row.Name ?? "",
            row.Group ?? "");
        if (column == "Formula" && ColorField.Matches(row.Type))
            PickFormula(e);
    }

    private void FormulaTap(object? sender, GridCellTappedEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        if ((e.Column?.MappingName ?? "") != "Formula")
            return;

        if (e.Record is not AdvancedTree.AdvancedRow row || !ColorField.Matches(row.Type))
            return;

        if (!PropertyColumns.CanEdit("Formula", PropertyColumns.IsLocked(row), GeometryPrimitive.Is(row.Name)))
            return;

        var index = e.RowColumnIndex;
        var manager = Grid.SelectionController?.CurrentCellManager;
        if (manager is not null
            && (!manager.HasCurrentCell
                || manager.CurrentRowColumnIndex.RowIndex != index.RowIndex
                || manager.CurrentRowColumnIndex.ColumnIndex != index.ColumnIndex))
            Grid.MoveCurrentCell(index, false);

        Grid.Dispatcher.BeginInvoke(() =>
        {
            var current = Grid.SelectionController?.CurrentCellManager;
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
        if (owner is not null && ColorField.TryPick(owner, Grid.Session.Origin, out var hex))
        {
            Grid.Session.Note(hex, "Formula");
            Grid.Dispatcher.BeginInvoke(
                () => CellEnd(Grid, new CurrentCellEndEditEventArgs(Grid)),
                DispatcherPriority.Normal);
            return;
        }

        Grid.Session.Clear();
    }

    private void CellValidating(object? sender, CurrentCellValidatingEventArgs e)
    {
        var column = e.Column?.MappingName ?? "";
        if (column == "Formula"
            && Grid.Session.Row is AdvancedTree.AdvancedRow colorRow
            && ColorField.Matches(colorRow.Type)
            && Grid.Session.Typed is not null)
            return;

        if (_commit == PropertyListCommit.Draft
            && column == "Formula"
            && PropertyTypeHost.TryRead(Grid, out var live))
        {
            Grid.Session.Note(live, column);
            return;
        }

        if (_commit == PropertyListCommit.Draft && column == "Formula")
            return;

        Grid.Session.Note(e.NewValue?.ToString() ?? "", column);
    }

    private void CellEnd(object? sender, CurrentCellEndEditEventArgs e)
    {
        try
        {
            var session = Grid.Session;
            var row = session.Row as AdvancedTree.AdvancedRow
                ?? Grid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as AdvancedTree.AdvancedRow;
            var column = session.Column;
            string? text;
            if (column == "Formula"
                && ColorField.Matches(row?.Type)
                && session.Typed is not null)
                text = session.Typed;
            else if (_commit == PropertyListCommit.Draft
                && column == "Formula"
                && PropertyTypeHost.TryRead(Grid, out var live))
                text = live;
            else
                text = session.Typed ?? (row is null ? null : ValueOf(row, column));

            var origin = session.Origin;
            var keyGroup = session.Group;
            var keyName = session.KeyName;
            var open = session.Open;
            var rowIndex = e.RowColumnIndex.RowIndex;
            if (row is not null && !ReferenceEquals(Grid.GetRecordAtRowIndex(rowIndex), row))
            {
                var resolved = Grid.ResolveToRowIndex(row);
                if (resolved >= 0)
                    rowIndex = resolved;
            }

            session.Clear();
            if (!open || row is null || text is null || StoredColumn(column).Length == 0)
                return;

            if (column == "Name" || column == "Lock" || column == "Lightbulb")
                text = text.Trim();

            if (_commit == PropertyListCommit.Definition
                && column == "Lock"
                && string.Equals(origin, "True", StringComparison.OrdinalIgnoreCase)
                && string.Equals(text, "False", StringComparison.OrdinalIgnoreCase)
                && !PropertyRowCommands.ConfirmDeveloperUnlock(Window.GetWindow(this)))
            {
                Assign(row, column, origin);
                Grid.UpdateDataRow(rowIndex);
                return;
            }

            if (string.Equals(text, origin, StringComparison.Ordinal))
            {
                Assign(row, column, origin);
                Grid.UpdateDataRow(rowIndex);
                Grid.Compute(_target, _folder);
                return;
            }

            if (_commit == PropertyListCommit.Definition)
                EndDefinition(row, column, text, origin, keyGroup, keyName, rowIndex);
            else
                EndDraft(row, column, text, origin, rowIndex);
        }
        finally
        {
            RefreshCommands();
        }
    }

    private void EndDraft(AdvancedTree.AdvancedRow row, string column, string text, string origin, int rowIndex)
    {
        if (Refused(row, column))
        {
            Restore(row, column, origin, rowIndex, "The value was not saved.");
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

            Grid.Compute(_target, _folder);
            Grid.UpdateDataRow(rowIndex);
            NoteRow(row);
            return;
        }

        if (GeometryPrimitive.Is(row.Name) || !TryFill(column, text, out var filled))
        {
            Restore(row, column, origin, rowIndex, "The value was not saved.");
            return;
        }

        Assign(row, column, filled);
        Grid.Compute(_target, _folder);
        Grid.UpdateDataRow(rowIndex);
        NoteRow(row);
        if (column == "Lock")
            PaintLock();
    }

    private void EndDefinition(
        AdvancedTree.AdvancedRow row,
        string column,
        string text,
        string origin,
        string keyGroup,
        string keyName,
        int rowIndex)
    {
        if (keyGroup.Length == 0 || keyName.Length == 0 || GeometryPrimitive.Is(keyName))
        {
            Restore(row, column, origin, rowIndex, "The value was not saved.");
            return;
        }

        var target = Definition(keyGroup);
        var store = new PropertyStore();
        PropertyValue? stored;
        while (true)
        {
            try
            {
                stored = store.Read(target, keyName);
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                Assign(row, column, origin);
                Grid.UpdateDataRow(rowIndex);
                Grid.Compute(_target, _folder);
                return;
            }
            catch (Exception error)
            {
                Restore(row, column, origin, rowIndex, ReadMessage(error));
                return;
            }
        }

        if (stored is null
            || !TryApply(column, text, keyGroup, keyName, stored, out var value, out var nextTarget, out var nextKey))
        {
            Restore(row, column, origin, rowIndex, "The value was not saved.");
            return;
        }

        var moved = !string.Equals(nextTarget.Id ?? "", target.Id ?? "", StringComparison.Ordinal)
            || !string.Equals(nextKey, keyName, StringComparison.Ordinal);
        while (true)
        {
            try
            {
                if (moved)
                {
                    if (store.Read(nextTarget, nextKey) is not null
                        || store.WriteDefinition(nextTarget, nextKey, value) != 1)
                    {
                        Restore(row, column, origin, rowIndex, "The value was not saved.");
                        return;
                    }
                }
                else if (store.WriteDefinition(target, keyName, value) != 1)
                {
                    Restore(row, column, origin, rowIndex, "The value was not saved.");
                    return;
                }

                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                Assign(row, column, origin);
                Grid.UpdateDataRow(rowIndex);
                Grid.Compute(_target, _folder);
                return;
            }
            catch (Exception error)
            {
                Restore(row, column, origin, rowIndex, SavedMessage(error));
                return;
            }
        }

        if (moved)
        {
            while (true)
            {
                try
                {
                    if (store.DeleteDefinition(target, keyName) != 1)
                    {
                        LoadDefinition();
                        ShowMessage("The value was not saved.");
                        return;
                    }

                    break;
                }
                catch (Exception error) when (ExternalFault.Is(error))
                {
                    var choice = ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel);
                    LoadDefinition();
                    if (choice == ExternalFault.Choice.Retry)
                        continue;

                    return;
                }
                catch (Exception error)
                {
                    LoadDefinition();
                    ShowMessage(SavedMessage(error));
                    return;
                }
            }
        }

        if (!string.Equals(nextTarget.Id ?? "", target.Id ?? "", StringComparison.Ordinal))
        {
            LoadDefinition();
            return;
        }

        PropertyValue? shown;
        while (true)
        {
            try
            {
                shown = store.Read(nextTarget, nextKey);
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                Assign(row, column, origin);
                Grid.UpdateDataRow(rowIndex);
                Grid.Compute(_target, _folder);
                return;
            }
            catch (Exception error)
            {
                Restore(row, column, origin, rowIndex, ReadMessage(error));
                return;
            }
        }

        if (shown is null)
        {
            Grid.Compute(_target, _folder);
            return;
        }

        ApplyDefinition(row, nextTarget, shown);
        Grid.Compute(_target, _folder);
        Grid.UpdateDataRow(rowIndex);
        if (column == "Lock")
            PaintLock();
    }

    private bool StoreOrder(IReadOnlyList<object> order)
    {
        if (_commit == PropertyListCommit.Definition)
            return StoreDefinitionOrder(order);

        return StoreDraftOrder(order);
    }

    private bool StoreDraftOrder(IReadOnlyList<object> order)
    {
        if (Grid.ItemsSource is not ObservableCollection<AdvancedTree.AdvancedRow> rows)
            return false;

        var prior = new Dictionary<AdvancedTree.AdvancedRow, int>();
        foreach (var row in rows)
            prior[row] = row.OrderIndex;

        var next = new List<AdvancedTree.AdvancedRow>();
        var index = 0;
        foreach (var entry in order)
        {
            if (entry is not AdvancedTree.AdvancedRow row)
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

        Grid.Compute(_target, _folder, rows);
        foreach (var row in rows)
        {
            if (!prior.TryGetValue(row, out var orderIndex) || orderIndex != row.OrderIndex)
                NoteRow(row);
        }

        return true;
    }

    private bool StoreDefinitionOrder(IReadOnlyList<object> order)
    {
        var store = new PropertyStore();
        var pending = new List<(PropertyTarget Target, string Key, PropertyValue Value)>();
        for (var i = 0; i < order.Count; i++)
        {
            if (order[i] is not AdvancedTree.AdvancedRow row)
                continue;

            var label = row.OriginName ?? "";
            if (label.Length == 0)
                label = row.Name ?? "";

            var group = row.Group ?? "";
            if (label.Length == 0 || group.Length == 0 || GeometryPrimitive.Is(label))
                continue;

            while (true)
            {
                try
                {
                    var target = Definition(group);
                    var stored = store.Read(target, label);
                    if (stored is null)
                        return false;

                    pending.Add((target, label, Copy(stored, orderIndex: i)));
                    break;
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

        if (pending.Count == 0)
            return false;

        while (true)
        {
            try
            {
                foreach (var row in pending)
                {
                    if (store.WriteDefinition(row.Target, row.Key, row.Value) != 1)
                    {
                        LoadDefinition();
                        return false;
                    }
                }

                break;
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                var choice = ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel);
                LoadDefinition();
                if (choice == ExternalFault.Choice.Retry)
                    continue;

                return false;
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                LoadDefinition();
                return false;
            }
        }

        LoadDefinition();
        return true;
    }

    private void Restore(AdvancedTree.AdvancedRow row, string column, string origin, int rowIndex, string message)
    {
        Assign(row, column, origin);
        Grid.UpdateDataRow(rowIndex);
        Grid.Compute(_target, _folder);
        ShowMessage(message);
    }

    private void ShowMessage(string message)
    {
        var title = _commit == PropertyListCommit.Definition ? "Developer" : "Advanced";
        var owner = Window.GetWindow(this);
        if (owner is null)
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            MessageBox.Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void SaveEdit(AdvancedTree.AdvancedRow row, string group, string label, PropertyEdit edited)
    {
        var store = new PropertyStore();
        var target = Definition(group);
        while (true)
        {
            try
            {
                if (!WriteScale(store, edited.Units))
                {
                    LoadDefinition();
                    ShowMessage("The value was not saved.");
                    return;
                }

                if (!WriteChanged(store, row, target, label, edited))
                {
                    PropertyColumns.WriteScaleFormula(Grid.ItemsSource as IEnumerable, edited.Units);
                    ShowStored(store, row, target, label, "The value was not saved.");
                    return;
                }

                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                PropertyColumns.WriteScaleFormula(Grid.ItemsSource as IEnumerable, edited.Units);
                ShowStored(store, row, target, label, null);
                return;
            }
            catch (Exception error)
            {
                PropertyColumns.WriteScaleFormula(Grid.ItemsSource as IEnumerable, edited.Units);
                ShowStored(store, row, target, label, SavedMessage(error));
                return;
            }
        }

        PropertyColumns.WriteScaleFormula(Grid.ItemsSource as IEnumerable, edited.Units);
        ShowStored(store, row, target, label, null);
    }

    private static bool WriteScale(PropertyStore store, string? formula)
    {
        var text = formula ?? "";
        var target = Definition(PropertyColumns.ScaleGroup);
        var stored = store.Read(target, PropertyColumns.ScaleName);
        if (stored is null)
            return false;

        if (string.Equals(stored.Formula ?? "", text, StringComparison.Ordinal))
            return true;

        return store.WriteDefinition(target, PropertyColumns.ScaleName, Copy(stored, formula: text)) == 1;
    }

    private static bool WriteChanged(
        PropertyStore store,
        AdvancedTree.AdvancedRow row,
        PropertyTarget target,
        string label,
        PropertyEdit edited)
    {
        var type = edited.Type ?? "";
        var typeChanged = !string.Equals(row.Type ?? "", type, StringComparison.Ordinal);
        var placesChanged = row.DecimalPlaces != edited.DecimalPlaces;
        var hiddenChanged = row.Hidden != edited.Hidden;
        var locked = string.Equals(row.Lock, "True", StringComparison.OrdinalIgnoreCase);
        var lockChanged = locked != edited.Locked;
        if (!typeChanged && !placesChanged && !hiddenChanged && !lockChanged)
            return true;

        if (typeChanged && !AppCatalog.AcceptsType(type))
            return false;

        var stored = store.Read(target, label);
        if (stored is null)
            return false;

        return store.WriteDefinition(
            target,
            label,
            Copy(
                stored,
                locked: lockChanged ? edited.Locked : null,
                type: typeChanged ? type : null,
                decimalPlaces: placesChanged ? edited.DecimalPlaces : null,
                hidden: hiddenChanged ? edited.Hidden : null)) == 1;
    }

    private void ShowStored(PropertyStore store, AdvancedTree.AdvancedRow row, PropertyTarget target, string label, string? message)
    {
        var stored = store.Read(target, label);
        if (stored is not null)
        {
            ApplyDefinition(row, target, stored);
            var rowIndex = Grid.ResolveToRowIndex(row);
            if (rowIndex >= 0)
                Grid.UpdateDataRow(rowIndex);
        }

        Grid.Compute(_target, _folder);
        PaintLock();
        if (message is null)
            return;

        ShowMessage(message);
    }

    private static bool TryApply(
        string column,
        string text,
        string keyGroup,
        string keyName,
        PropertyValue stored,
        out PropertyValue value,
        out PropertyTarget nextTarget,
        out string nextKey)
    {
        value = Copy(stored);
        nextTarget = Definition(keyGroup);
        nextKey = keyName;
        switch (column)
        {
            case "Name":
                var label = text.Trim();
                if (label.Length == 0 || GeometryPrimitive.Is(label))
                    return false;

                nextKey = label;
                return true;
            case "Group":
                if (!AppCatalog.IsKnownGroup(text))
                    return false;

                nextTarget = Definition(text);
                return true;
            case "Formula":
                value = Copy(stored, formula: text);
                return true;
            case "InputUnits":
                if (!PropertyColumns.TryEditUnit("InputUnits", text, out var inputEdit))
                    return false;

                value = Copy(stored, inputUnits: inputEdit.Input, units: inputEdit.Output);
                return true;
            case "OutputUnits":
                if (!PropertyColumns.TryEditUnit("OutputUnits", text, out var outputEdit))
                    return false;

                value = Copy(stored, units: outputEdit.Output);
                return true;
            case "Lock":
                if (string.Equals(text, "True", StringComparison.OrdinalIgnoreCase))
                {
                    value = Copy(stored, locked: true);
                    return true;
                }

                if (string.Equals(text, "False", StringComparison.OrdinalIgnoreCase))
                {
                    value = Copy(stored, locked: false);
                    return true;
                }

                return false;
            case "Lightbulb":
                if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var input))
                    return false;

                value = Copy(stored, input: input);
                return true;
            case "AdvancedGroup":
                value = Copy(stored, advancedGroup: text);
                return true;
            default:
                return false;
        }
    }

    private static PropertyValue Copy(
        PropertyValue stored,
        string? formula = null,
        string? inputUnits = null,
        string? units = null,
        int? input = null,
        bool? locked = null,
        string? advancedGroup = null,
        int? orderIndex = null,
        string? type = null,
        int? decimalPlaces = null,
        int? hidden = null)
    {
        return new PropertyValue
        {
            Name = stored.Name ?? "",
            Formula = formula ?? stored.Formula ?? "",
            InputUnits = inputUnits ?? stored.InputUnits ?? "",
            Units = units ?? stored.Units ?? "",
            ValueType = stored.ValueType ?? "",
            Input = input ?? stored.Input,
            Locked = locked ?? stored.Locked,
            AdvancedGroup = advancedGroup ?? stored.AdvancedGroup ?? "",
            OrderIndex = orderIndex ?? stored.OrderIndex,
            Type = type ?? stored.Type ?? "",
            DecimalPlaces = decimalPlaces ?? stored.DecimalPlaces,
            Hidden = hidden ?? stored.Hidden,
            OnForm = stored.OnForm,
            FormOrder = stored.FormOrder,
            FormWidth = stored.FormWidth ?? "",
            FormHeight = stored.FormHeight ?? "",
            FormX = stored.FormX ?? "",
            FormY = stored.FormY ?? "",
            FormLabelGap = stored.FormLabelGap ?? "",
            FormLeadingGap = stored.FormLeadingGap ?? "",
            InputCondition = stored.InputCondition ?? "",
            FormPlacement = stored.FormPlacement ?? "",
            Label = stored.Label ?? "",
            Unit = stored.Unit ?? ""
        };
    }

    private static PropertyValue NewValue(PropertyEdit edited, string label, string type, int orderIndex)
    {
        return new PropertyValue
        {
            Name = label,
            Formula = "",
            InputUnits = "",
            Units = "",
            ValueType = string.Equals(type, AppCatalog.TypeText, StringComparison.Ordinal)
                ? AppCatalog.TypeText
                : AppCatalog.TypeNumber,
            Input = 0,
            Locked = edited.Locked,
            AdvancedGroup = "",
            OrderIndex = orderIndex,
            Type = type,
            DecimalPlaces = edited.DecimalPlaces,
            Hidden = edited.Hidden,
            Label = "",
            Unit = ""
        };
    }

    private static PropertyTarget Definition(string group)
    {
        return new PropertyTarget
        {
            Level = PropertyLevel.Definition,
            Id = group ?? ""
        };
    }

    private int NextOrder()
    {
        if (Grid.ItemsSource is ObservableCollection<AdvancedTree.AdvancedRow> rows)
            return rows.Count;

        return 0;
    }

    private static string SavedMessage(Exception error)
    {
        return string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
    }

    private static string ReadMessage(Exception error)
    {
        return string.IsNullOrEmpty(error.Message) ? "The list was not read." : error.Message;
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

    private string StoredColumn(string column)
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
            case "Group":
                return _commit == PropertyListCommit.Definition ? column : "";
            default:
                return "";
        }
    }

    private static string ValueOf(AdvancedTree.AdvancedRow row, string column)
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

    private static void Assign(AdvancedTree.AdvancedRow row, string column, string value)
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

    private void BuildColumns()
    {
        if (_columns)
            return;

        _columns = true;
        Grid.Columns.Clear();
        Grid.GroupColumnDescriptions.Clear();
        if (_commit == PropertyListCommit.Definition)
            BuildDefinitionColumns();
        else
            BuildDraftColumns();
    }

    private void BuildDraftColumns()
    {
        Grid.Columns.Add(TextColumn("Name", "Name"));
        Grid.Columns.Add(new GridTemplateColumn
        {
            HeaderText = "Formula",
            MappingName = "Formula",
            CellTemplate = FormulaView(),
            EditTemplate = FormulaEdit()
        });
        Grid.Columns.Add(UnitColumn("Input Units", "InputUnits"));
        Grid.Columns.Add(TextColumn("Result", "Result", false));
        Grid.Columns.Add(UnitColumn("Output Units", "OutputUnits"));
        Grid.Columns.Add(TextColumn("Lock", "Lock"));
        Grid.Columns.Add(TextColumn("Lightbulb", "Lightbulb"));
        Grid.Columns.Add(new GridTextColumn
        {
            HeaderText = "AdvancedGroup",
            MappingName = "AdvancedGroup",
            IsHidden = true
        });
        Grid.Columns.Add(new GridCheckBoxColumn
        {
            HeaderText = "On form",
            MappingName = "OnForm"
        });
        Grid.GroupColumnDescriptions.Add(new GroupColumnDescription { ColumnName = "AdvancedGroup" });
    }

    private void BuildDefinitionColumns()
    {
        Grid.Columns.Add(new GridComboBoxColumn
        {
            HeaderText = "Group",
            MappingName = "Group",
            IsEditable = false,
            ItemsSource = AppCatalog.KnownGroups
        });
        Grid.Columns.Add(TextColumn("Name", "Name"));
        Grid.Columns.Add(TextColumn("Formula", "Formula"));
        Grid.Columns.Add(UnitColumn("Input Units", "InputUnits"));
        Grid.Columns.Add(TextColumn("Result", "Result", false));
        Grid.Columns.Add(UnitColumn("Output Units", "OutputUnits"));
        Grid.Columns.Add(TextColumn("Lock", "Lock"));
        Grid.Columns.Add(TextColumn("Lightbulb", "Lightbulb"));
        Grid.Columns.Add(new GridTextColumn
        {
            HeaderText = "AdvancedGroup",
            MappingName = "AdvancedGroup",
            IsHidden = true
        });
        Grid.GroupColumnDescriptions.Add(new GroupColumnDescription { ColumnName = "Group" });
        ColorField.UseFormulaSwatch(Grid);
    }

    private static GridTextColumn TextColumn(string header, string name, bool edit = true)
    {
        return new GridTextColumn
        {
            HeaderText = header,
            MappingName = name,
            AllowEditing = edit
        };
    }

    private static GridComboBoxColumn UnitColumn(string header, string name)
    {
        return new GridComboBoxColumn
        {
            HeaderText = header,
            MappingName = name,
            IsEditable = false,
            ItemsSource = PropertyColumns.Units
        };
    }

    private static DataTemplate FormulaView()
    {
        var template = new DataTemplate();
        var factory = new FrameworkElementFactory(typeof(PropertyTypeHost));
        factory.SetBinding(PropertyTypeHost.ValueProperty, new Binding(nameof(AdvancedTree.AdvancedRow.Formula))
        {
            Mode = BindingMode.OneWay
        });
        template.VisualTree = factory;
        return template;
    }

    private static DataTemplate FormulaEdit()
    {
        var template = new DataTemplate();
        var factory = new FrameworkElementFactory(typeof(PropertyTypeHost));
        factory.SetValue(PropertyTypeHost.EditingProperty, true);
        template.VisualTree = factory;
        return template;
    }

    private void ApplyGroupOrder()
    {
        IReadOnlyList<AdvancedGroupRecord> order;
        while (true)
        {
            try
            {
                order = new AppCatalog().ReadAdvancedGroups();
                break;
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                ShowMessage(ReadMessage(error));
                return;
            }
        }

        GroupColumnDescription? description = null;
        foreach (var column in Grid.GroupColumnDescriptions)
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
        var index = Grid.GroupColumnDescriptions.IndexOf(description);
        if (index >= 0)
        {
            Grid.GroupColumnDescriptions.RemoveAt(index);
            Grid.GroupColumnDescriptions.Insert(index, description);
        }

        if (Grid.View is CollectionViewAdv view)
            view.Refresh();
    }

    private static AdvancedTree.AdvancedRow? Find(ObservableCollection<AdvancedTree.AdvancedRow> rows, string key)
    {
        foreach (var row in rows)
        {
            if (string.Equals(row.Key(), key, StringComparison.Ordinal))
                return row;
        }

        return null;
    }

    private bool Refused(AdvancedTree.AdvancedRow row, string column)
    {
        if (!IsInstance(row))
            return false;

        if (column == "Name")
            return true;

        return AdvancedTree.AdvancedRow.Held(row.Key());
    }

    private bool IsInstance(AdvancedTree.AdvancedRow row)
    {
        var key = row.Key();
        return key.Length > 0
            && _draft.TryGetValue(key, out var draft)
            && draft.Target.Level == PropertyLevel.Instance;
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
}
