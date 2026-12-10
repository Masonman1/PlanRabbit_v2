using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.Grid.Helpers;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class DeveloperView : UserControl
{
    public DeveloperView()
    {
        InitializeComponent();
        ColorField.UseFormulaSwatch(DeveloperGrid);
        ListRowFormat.ApplyVisibleFace(LightbulbToggle);
        DeveloperGrid.CurrentCellValidating += CellValidating;
        DeveloperGrid.CellTapped += FormulaTap;
        DeveloperGrid.CommitOrder = StoreOrder;
        DeveloperGrid.SelectionChanged += (_, _) => RefreshCommands();
        RefreshCommands();
    }

    private void Shown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
            LoadRows();
    }

    private void LoadRows()
    {
        var rows = new ObservableCollection<DeveloperRow>();
        var store = new PropertyStore();
        foreach (var call in store.DefinitionKeys())
        {
            var stored = store.Read(call.Target, call.Key);
            if (stored is null)
                continue;

            var row = new DeveloperRow();
            Apply(row, call.Target, stored);
            rows.Add(row);
        }

        DeveloperGrid.Compute(GeometryPrimitive.Target.Catalog, "", rows);
        DeveloperGrid.ItemsSource = rows;
        ShowRows();
        RefreshCommands();
    }

    private void LightbulbToggleChanged(object sender, RoutedEventArgs e)
    {
        DeveloperGrid.SelectionController?.CurrentCellManager?.EndEdit(true);
        ListRowFormat.ApplyVisibleFace(LightbulbToggle);
        ShowRows();
    }

    private void ShowHiddenToggleChanged(object sender, RoutedEventArgs e)
    {
        ShowRows();
    }

    private void ShowRows()
    {
        DeveloperGrid.ShowLit(LightbulbToggle.IsChecked == true, ShowHiddenToggle.IsChecked == true);
    }

    private void PaintLock()
    {
        DeveloperGrid.RefreshRows();
        ShowRows();
    }

    private void CellBegin(object sender, CurrentCellBeginEditEventArgs e)
    {
        var row = DeveloperGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as DeveloperRow;
        var column = e.Column?.MappingName ?? "";
        DeveloperGrid.Session.Clear();
        if (row is null || !PropertyColumns.CanEdit(column, PropertyColumns.IsLocked(row), GeometryPrimitive.Is(row.Name)))
        {
            e.Cancel = true;
            return;
        }

        DeveloperGrid.Session.Begin(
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

        if (e.Record is not DeveloperRow row || !ColorField.Matches(row.Type))
            return;

        if (!PropertyColumns.CanEdit("Formula", PropertyColumns.IsLocked(row), GeometryPrimitive.Is(row.Name)))
            return;

        var index = e.RowColumnIndex;
        var manager = DeveloperGrid.SelectionController?.CurrentCellManager;
        if (manager is not null
            && (!manager.HasCurrentCell
                || manager.CurrentRowColumnIndex.RowIndex != index.RowIndex
                || manager.CurrentRowColumnIndex.ColumnIndex != index.ColumnIndex))
            DeveloperGrid.MoveCurrentCell(index, false);

        DeveloperGrid.Dispatcher.BeginInvoke(() =>
        {
            var current = DeveloperGrid.SelectionController?.CurrentCellManager;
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
        if (owner is not null && ColorField.TryPick(owner, DeveloperGrid.Session.Origin, out var hex))
        {
            DeveloperGrid.Session.Note(hex, "Formula");
            DeveloperGrid.Dispatcher.BeginInvoke(
                () => CellEnd(DeveloperGrid, new CurrentCellEndEditEventArgs(DeveloperGrid)),
                DispatcherPriority.Normal);
            return;
        }

        DeveloperGrid.Session.Clear();
    }

    private void CellValidating(object? sender, CurrentCellValidatingEventArgs e)
    {
        var column = e.Column?.MappingName ?? "";
        if (column == "Formula"
            && DeveloperGrid.Session.Row is DeveloperRow colorRow
            && ColorField.Matches(colorRow.Type)
            && DeveloperGrid.Session.Typed is not null)
            return;

        DeveloperGrid.Session.Note(e.NewValue?.ToString() ?? "", column);
    }

    private void CellEnd(object sender, CurrentCellEndEditEventArgs e)
    {
        try
        {
        var session = DeveloperGrid.Session;
        var row = session.Row as DeveloperRow
            ?? DeveloperGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as DeveloperRow;
        var column = session.Column;
        var text = session.Typed ?? (row is null ? null : ValueOf(row, column));
        var origin = session.Origin;
        var keyGroup = session.Group;
        var keyName = session.KeyName;
        var open = session.Open;
        var rowIndex = e.RowColumnIndex.RowIndex;
        if (row is not null && !ReferenceEquals(DeveloperGrid.GetRecordAtRowIndex(rowIndex), row))
        {
            var resolved = DeveloperGrid.ResolveToRowIndex(row);
            if (resolved >= 0)
                rowIndex = resolved;
        }

        session.Clear();
        if (!open || row is null || text is null || StoredColumn(column).Length == 0)
            return;

        if (column == "Name" || column == "Lock" || column == "Lightbulb")
            text = text.Trim();

        if (column == "Lock"
            && string.Equals(origin, "True", StringComparison.OrdinalIgnoreCase)
            && string.Equals(text, "False", StringComparison.OrdinalIgnoreCase)
            && !PropertyRowCommands.ConfirmDeveloperUnlock(Window.GetWindow(this)))
        {
            Assign(row, column, origin);
            DeveloperGrid.UpdateDataRow(rowIndex);
            return;
        }

        if (string.Equals(text, origin, StringComparison.Ordinal))
        {
            Assign(row, column, origin);
            DeveloperGrid.UpdateDataRow(rowIndex);
            DeveloperGrid.Compute(GeometryPrimitive.Target.Catalog, "");
            return;
        }

        if (keyGroup.Length == 0 || keyName.Length == 0 || GeometryPrimitive.Is(keyName))
        {
            Restore(row, column, origin, rowIndex, "The value was not saved.");
            return;
        }

        var target = Definition(keyGroup);
        var store = new PropertyStore();
        PropertyValue? stored;
        try
        {
            stored = store.Read(target, keyName);
        }
        catch (Exception error)
        {
            Restore(row, column, origin, rowIndex, SavedMessage(error));
            return;
        }

        if (stored is null
            || !TryApply(column, text, keyGroup, keyName, stored, out var value, out var nextTarget, out var nextKey))
        {
            Restore(row, column, origin, rowIndex, "The value was not saved.");
            return;
        }

        var moved = !string.Equals(nextTarget.Id ?? "", target.Id ?? "", StringComparison.Ordinal)
            || !string.Equals(nextKey, keyName, StringComparison.Ordinal);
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
        }
        catch (Exception error)
        {
            Restore(row, column, origin, rowIndex, SavedMessage(error));
            return;
        }

        if (moved)
        {
            try
            {
                if (store.DeleteDefinition(target, keyName) != 1)
                {
                    LoadRows();
                    ShowMessage("The value was not saved.");
                    return;
                }
            }
            catch (Exception error)
            {
                LoadRows();
                ShowMessage(SavedMessage(error));
                return;
            }
        }

        if (!string.Equals(nextTarget.Id ?? "", target.Id ?? "", StringComparison.Ordinal))
        {
            LoadRows();
            return;
        }

        PropertyValue? shown;
        try
        {
            shown = store.Read(nextTarget, nextKey);
        }
        catch (Exception error)
        {
            Restore(row, column, origin, rowIndex, SavedMessage(error));
            return;
        }

        if (shown is null)
        {
            DeveloperGrid.Compute(GeometryPrimitive.Target.Catalog, "");
            return;
        }

        Apply(row, nextTarget, shown);
        DeveloperGrid.Compute(GeometryPrimitive.Target.Catalog, "");
        DeveloperGrid.UpdateDataRow(rowIndex);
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
        var store = new PropertyStore();
        var pending = new List<(PropertyTarget Target, string Key, PropertyValue Value)>();
        for (var i = 0; i < order.Count; i++)
        {
            if (order[i] is not DeveloperRow row)
                continue;

            var label = row.OriginName ?? "";
            if (label.Length == 0)
                label = row.Name ?? "";

            var group = row.Group ?? "";
            if (label.Length == 0 || group.Length == 0 || GeometryPrimitive.Is(label))
                continue;

            try
            {
                var target = Definition(group);
                var stored = store.Read(target, label);
                if (stored is null)
                    return false;

                pending.Add((target, label, Copy(stored, orderIndex: i)));
            }
            catch (Exception error) when (error is InvalidOperationException
                or IOException
                or ArgumentException
                or DbException)
            {
                return false;
            }
        }

        if (pending.Count == 0)
            return false;

        try
        {
            foreach (var row in pending)
            {
                if (store.WriteDefinition(row.Target, row.Key, row.Value) != 1)
                {
                    LoadRows();
                    return false;
                }
            }
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            LoadRows();
            return false;
        }

        LoadRows();
        return true;
    }

    private void Restore(DeveloperRow row, string column, string origin, int rowIndex, string message)
    {
        Assign(row, column, origin);
        DeveloperGrid.UpdateDataRow(rowIndex);
        DeveloperGrid.Compute(GeometryPrimitive.Target.Catalog, "");
        var owner = Window.GetWindow(this);
        if (owner is null)
            MessageBox.Show(message, "Developer", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            MessageBox.Show(owner, message, "Developer", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private static void Apply(DeveloperRow row, PropertyTarget target, PropertyValue stored)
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

    private void NewPropertyClick(object sender, RoutedEventArgs e)
    {
        DeveloperGrid.SelectionController?.CurrentCellManager?.EndEdit(true);
        if (!PropertyRowCommands.TryNew(
                Window.GetWindow(this),
                PropertySurface.Developer,
                AppCatalog.KnownGroups,
                out var edited,
                PropertyColumns.ScaleFormula(DeveloperGrid.ItemsSource as System.Collections.IEnumerable)))
            return;

        var group = edited.Group ?? "";
        var label = (edited.Name ?? "").Trim();
        var type = edited.Type ?? "";
        var target = Definition(group);
        var store = new PropertyStore();
        int written;
        try
        {
            if (label.Length == 0
                || !Known(group)
                || GeometryPrimitive.Is(label)
                || !AppCatalog.AcceptsType(type)
                || store.Read(target, label) is not null)
                written = 0;
            else
                written = store.WriteDefinition(target, label, NewValue(edited, label, type, NextOrder()));
        }
        catch (Exception error)
        {
            LoadRows();
            ShowMessage(SavedMessage(error));
            return;
        }

        if (written == 1 && !WriteScale(store, edited.Units))
        {
            LoadRows();
            ShowMessage("The value was not saved.");
            return;
        }

        LoadRows();
        if (written != 1)
            ShowMessage("The value was not saved.");
    }

    private void EditPropertyClick(object sender, RoutedEventArgs e)
    {
        DeveloperGrid.SelectionController?.CurrentCellManager?.EndEdit(true);
        if (SelectedRow() is not DeveloperRow row)
            return;

        var group = row.Group ?? "";
        var label = row.OriginName ?? "";
        var command = CommandRow(row);
        if (!PropertyRowCommands.TryEdit(
                Window.GetWindow(this),
                PropertySurface.Developer,
                command,
                row.Type ?? "",
                PropertyColumns.ScaleFormula(DeveloperGrid.ItemsSource as System.Collections.IEnumerable),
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

    private void DeletePropertyClick(object sender, RoutedEventArgs e)
    {
        DeveloperGrid.SelectionController?.CurrentCellManager?.EndEdit(true);
        if (SelectedRow() is not DeveloperRow row)
            return;

        if (!PropertyRowCommands.AllowDelete(PropertySurface.Developer, CommandRow(row)))
            return;

        var group = row.Group ?? "";
        var label = row.OriginName ?? "";
        var store = new PropertyStore();
        int written;
        try
        {
            written = store.DeleteDefinition(Definition(group), label);
        }
        catch (Exception error)
        {
            LoadRows();
            ShowMessage(SavedMessage(error));
            return;
        }

        LoadRows();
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
        DeveloperGrid.SelectionController?.CurrentCellManager?.EndEdit(true);
        if (SelectedRow() is not DeveloperRow row || !CanPush(row))
            return;

        var source = Definition(row.Group ?? "");
        var key = group ? "" : StoredName(row);
        var store = new PropertyStore();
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
        }
        catch (Exception error)
        {
            ShowMessage(SavedMessage(error));
        }
    }

    private void RefreshCommands()
    {
        var row = SelectedRow();
        var command = CommandRow(row);
        NewPropertyButton.IsEnabled = PropertyRowCommands.AllowNew(PropertySurface.Developer);
        EditPropertyButton.IsEnabled = PropertyRowCommands.AllowEdit(PropertySurface.Developer, command);
        DeletePropertyButton.IsEnabled = PropertyRowCommands.AllowDelete(PropertySurface.Developer, command);
        var canPush = CanPush(row);
        PushPropertyButton.IsEnabled = canPush;
        PushGroupButton.IsEnabled = canPush;
    }

    private static bool CanPush(DeveloperRow? row)
    {
        if (row is null)
            return false;

        return (row.Group ?? "").Length > 0 && StoredName(row).Length > 0;
    }

    private static string StoredName(DeveloperRow row)
    {
        var label = row.OriginName ?? "";
        if (label.Length == 0)
            label = row.Name ?? "";

        return label;
    }

    private DeveloperRow? SelectedRow()
    {
        if (DeveloperGrid.CurrentCellInfo is { IsDataRowCell: true, RowData: DeveloperRow current })
            return current;

        var manager = DeveloperGrid.SelectionController?.CurrentCellManager;
        if (manager is not { HasCurrentCell: true })
            return null;

        return DeveloperGrid.GetRecordAtRowIndex(manager.CurrentRowColumnIndex.RowIndex) as DeveloperRow;
    }

    private static PropertyCommandRow CommandRow(DeveloperRow? row)
    {
        if (row is null)
            return new PropertyCommandRow();

        var label = row.OriginName ?? "";
        return new PropertyCommandRow
        {
            Group = row.Group ?? "",
            Name = label,
            Locked = string.Equals(row.Lock, "True", StringComparison.OrdinalIgnoreCase),
            Primitive = GeometryPrimitive.Is(row.Name) || GeometryPrimitive.Is(label),
            Selected = true
        };
    }

    private int NextOrder()
    {
        if (DeveloperGrid.ItemsSource is ObservableCollection<DeveloperRow> rows)
            return rows.Count;

        return 0;
    }

    private void ShowMessage(string message)
    {
        var owner = Window.GetWindow(this);
        if (owner is null)
            MessageBox.Show(message, "Developer", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            MessageBox.Show(owner, message, "Developer", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void SaveEdit(DeveloperRow row, string group, string label, PropertyEdit edited)
    {
        var store = new PropertyStore();
        var target = Definition(group);
        try
        {
            if (!WriteScale(store, edited.Units))
            {
                LoadRows();
                ShowMessage("The value was not saved.");
                return;
            }

            if (!WriteChanged(store, row, target, label, edited))
            {
                PropertyColumns.WriteScaleFormula(DeveloperGrid.ItemsSource as System.Collections.IEnumerable, edited.Units);
                ShowStored(store, row, target, label, "The value was not saved.");
                return;
            }
        }
        catch (Exception error)
        {
            PropertyColumns.WriteScaleFormula(DeveloperGrid.ItemsSource as System.Collections.IEnumerable, edited.Units);
            ShowStored(store, row, target, label, SavedMessage(error));
            return;
        }

        PropertyColumns.WriteScaleFormula(DeveloperGrid.ItemsSource as System.Collections.IEnumerable, edited.Units);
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
        DeveloperRow row,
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

    private void ShowStored(PropertyStore store, DeveloperRow row, PropertyTarget target, string label, string? message)
    {
        var stored = store.Read(target, label);
        if (stored is not null)
        {
            Apply(row, target, stored);
            var rowIndex = DeveloperGrid.ResolveToRowIndex(row);
            if (rowIndex >= 0)
                DeveloperGrid.UpdateDataRow(rowIndex);
        }

        DeveloperGrid.Compute(GeometryPrimitive.Target.Catalog, "");
        PaintLock();
        if (message is null)
            return;

        var owner = Window.GetWindow(this);
        if (owner is null)
            MessageBox.Show(message, "Developer", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            MessageBox.Show(owner, message, "Developer", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                if (!Known(text))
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

    private static bool Known(string group)
    {
        foreach (var name in AppCatalog.KnownGroups)
        {
            if (string.Equals(name, group, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static string SavedMessage(Exception error)
    {
        return string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
    }

    private static string StoredColumn(string column)
    {
        switch (column)
        {
            case "Name":
                return "Name";
            case "Formula":
                return "Formula";
            case "InputUnits":
                return "InputUnits";
            case "OutputUnits":
                return "Units";
            case "Lock":
                return "Locked";
            case "Lightbulb":
                return "Input";
            case "AdvancedGroup":
                return "AdvancedGroup";
            case "Group":
                return "Group";
            default:
                return "";
        }
    }

    private static string ValueOf(DeveloperRow row, string column)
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

    private static void Assign(DeveloperRow row, string column, string value)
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

    private sealed class DeveloperRow : IComputedRow, IPropertyFlag, IScaleRow, INotifyPropertyChanged
    {
        private string _group = "";

        private string _name = "";

        private string _formula = "";

        private string _inputUnits = "";

        private string _scaleFormula = "";

        private string _result = "";

        private string _outputUnits = "";

        private string _lock = "";

        private string _lightbulb = "";

        private string _advancedGroup = "";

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

        public string Group
        {
            get => _group;
            set => Set(ref _group, value, nameof(Group));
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

        public string OriginName { get; set; } = "";

        public string Type { get; set; } = "";

        public int DecimalPlaces { get; set; }

        public int Hidden { get; set; }

        internal void KeepUnits(string? input, string? output)
        {
            Set(ref _inputUnits, input ?? "", nameof(InputUnits));
            Set(ref _outputUnits, output ?? "", nameof(OutputUnits));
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
