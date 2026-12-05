using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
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
        ListRowFormat.ApplyVisibleFace(LightbulbToggle);
        DeveloperGrid.CurrentCellValidating += CellValidating;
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
        foreach (var record in new AppCatalog().ReadDefaultProperties())
        {
            var row = new DeveloperRow();
            ApplyStored(row, record);
            rows.Add(row);
        }

        DeveloperGrid.Compute(GeometryPrimitive.Target.Catalog, "", rows);
        DeveloperGrid.ItemsSource = rows;
        DeveloperGrid.ShowLit(LightbulbToggle.IsChecked == true);
        RefreshCommands();
    }

    private void LightbulbToggleChanged(object sender, RoutedEventArgs e)
    {
        DeveloperGrid.SelectionController?.CurrentCellManager?.EndEdit(true);
        ListRowFormat.ApplyVisibleFace(LightbulbToggle);
        DeveloperGrid.ShowLit(LightbulbToggle.IsChecked == true);
    }

    private void PaintLock()
    {
        DeveloperGrid.RefreshRows();
        DeveloperGrid.ShowLit(LightbulbToggle.IsChecked == true);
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
            CellEdit.Bag.DefaultProperty);
    }

    private void CellValidating(object? sender, CurrentCellValidatingEventArgs e)
    {
        DeveloperGrid.Session.Note(e.NewValue?.ToString() ?? "", e.Column?.MappingName ?? "");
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
        var write = session.Target;
        var open = session.Open;
        var rowIndex = e.RowColumnIndex.RowIndex;
        session.Clear();
        if (!open || write != CellEdit.Bag.DefaultProperty || row is null || text is null || StoredColumn(column).Length == 0)
            return;

        if (column == "Name" || column == "Lock" || column == "Lightbulb")
            text = text.Trim();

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

        if (!TryFill(column, text, keyGroup, keyName, out var record))
        {
            Restore(row, column, origin, rowIndex, "The value was not saved.");
            return;
        }

        var catalog = new AppCatalog();
        int written;
        try
        {
            var previous = column == "Name" ? keyName : column == "Group" ? keyGroup : null;
            written = catalog.WriteDefaultProperty(record, StoredColumn(column), previous);
        }
        catch (Exception error)
        {
            var message = string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
            Restore(row, column, origin, rowIndex, message);
            return;
        }

        if (written == 0)
        {
            Restore(row, column, origin, rowIndex, "The value was not saved.");
            return;
        }

        var stored = catalog.ReadDefaultProperty(record.Group, record.Label);
        if (stored is null)
        {
            DeveloperGrid.Compute(GeometryPrimitive.Target.Catalog, "");
            return;
        }

        if (column == "Group")
        {
            LoadRows();
            return;
        }

        ApplyStored(row, stored);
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
        var records = new List<PropertyRecord>();
        for (var i = 0; i < order.Count; i++)
        {
            if (order[i] is not DeveloperRow row)
                continue;

            var label = row.Name ?? "";
            var group = row.Group ?? "";
            if (label.Length == 0 || group.Length == 0 || GeometryPrimitive.Is(label))
                continue;

            records.Add(new PropertyRecord
            {
                Group = group,
                Label = label,
                OrderIndex = i
            });
        }

        if (records.Count == 0)
            return false;

        try
        {
            if (new AppCatalog().WriteDefaultOrder(records) != records.Count)
                return false;
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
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

    private static void ApplyStored(DeveloperRow row, PropertyRecord stored)
    {
        row.Group = stored.Group ?? "";
        row.Name = stored.Label ?? "";
        row.OriginLabel = stored.Label ?? "";
        row.Formula = stored.Formula ?? "";
        row.InputUnits = stored.InputUnits ?? "";
        row.OutputUnits = stored.Units ?? "";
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
        if (!PropertyRowCommands.TryNew(Window.GetWindow(this), PropertySurface.Developer, AppCatalog.KnownGroups, out var edited))
            return;

        var record = new PropertyRecord
        {
            Group = edited.Group ?? "",
            Label = edited.Label ?? "",
            Type = edited.Type ?? "",
            Units = edited.Units ?? "",
            DecimalPlaces = edited.DecimalPlaces,
            Hidden = edited.Hidden,
            Locked = edited.Locked,
            Formula = "",
            Input = 0,
            InputUnits = "",
            AdvancedGroup = "",
            OnForm = 0,
            OrderIndex = NextOrder()
        };
        var catalog = new AppCatalog();
        int written;
        try
        {
            written = catalog.InsertDefaultProperty(record);
        }
        catch (Exception error)
        {
            var message = string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
            LoadRows();
            ShowMessage(message);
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
        var label = row.OriginLabel ?? "";
        var command = CommandRow(row);
        if (!PropertyRowCommands.TryEdit(
                Window.GetWindow(this),
                PropertySurface.Developer,
                command,
                row.Type ?? "",
                row.OutputUnits ?? "",
                row.DecimalPlaces,
                row.Hidden,
                out var edited))
            return;

        if (!string.Equals(row.Group ?? "", group, StringComparison.Ordinal)
            || !string.Equals(row.OriginLabel ?? "", label, StringComparison.Ordinal))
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
        var label = row.OriginLabel ?? "";
        var catalog = new AppCatalog();
        int written;
        try
        {
            written = catalog.DeleteDefaultProperty(group, label);
        }
        catch (Exception error)
        {
            var message = string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
            LoadRows();
            ShowMessage(message);
            return;
        }

        LoadRows();
        if (written != 1)
            ShowMessage("The value was not saved.");
    }

    private void RefreshCommands()
    {
        var command = CommandRow(SelectedRow());
        NewPropertyButton.IsEnabled = PropertyRowCommands.AllowNew(PropertySurface.Developer);
        EditPropertyButton.IsEnabled = PropertyRowCommands.AllowEdit(PropertySurface.Developer, command);
        DeletePropertyButton.IsEnabled = PropertyRowCommands.AllowDelete(PropertySurface.Developer, command);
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

        var label = row.OriginLabel ?? "";
        return new PropertyCommandRow
        {
            Group = row.Group ?? "",
            Label = label,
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
        var record = new PropertyRecord
        {
            Group = group,
            Label = label,
            Type = edited.Type,
            Units = edited.Units ?? "",
            DecimalPlaces = edited.DecimalPlaces,
            Hidden = edited.Hidden,
            Locked = edited.Locked
        };
        var catalog = new AppCatalog();
        try
        {
            if (!WriteChanged(catalog, row, record))
            {
                ShowStored(catalog, row, group, label, "The value was not saved.");
                return;
            }
        }
        catch (Exception error)
        {
            var message = string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
            ShowStored(catalog, row, group, label, message);
            return;
        }

        ShowStored(catalog, row, group, label, null);
    }

    private static bool WriteChanged(AppCatalog catalog, DeveloperRow row, PropertyRecord record)
    {
        if (!string.Equals(row.Type ?? "", record.Type ?? "", StringComparison.Ordinal)
            && catalog.WriteDefaultProperty(record, "Type") != 1)
            return false;

        if (row.DecimalPlaces != record.DecimalPlaces
            && catalog.WriteDefaultProperty(record, "DecimalPlaces") != 1)
            return false;

        if (row.Hidden != record.Hidden
            && catalog.WriteDefaultProperty(record, "Hidden") != 1)
            return false;

        if (!string.Equals(row.OutputUnits ?? "", record.Units ?? "", StringComparison.Ordinal)
            && catalog.WriteDefaultProperty(record, "Units") != 1)
            return false;

        var locked = string.Equals(row.Lock, "True", StringComparison.OrdinalIgnoreCase);
        if (locked != record.Locked
            && catalog.WriteDefaultProperty(record, "Locked") != 1)
            return false;

        return true;
    }

    private void ShowStored(AppCatalog catalog, DeveloperRow row, string group, string label, string? message)
    {
        var stored = catalog.ReadDefaultProperty(group, label);
        if (stored is not null)
        {
            ApplyStored(row, stored);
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

    private static bool TryFill(
        string column,
        string text,
        string keyGroup,
        string keyName,
        out PropertyRecord record)
    {
        record = new PropertyRecord
        {
            Group = keyGroup,
            Label = keyName
        };
        switch (column)
        {
            case "Name":
                var label = text.Trim();
                if (label.Length == 0)
                    return false;

                record.Label = label;
                return true;
            case "Group":
                record.Group = text;
                return true;
            case "Formula":
                record.Formula = text;
                return true;
            case "InputUnits":
                if (!PropertyColumns.TryEditUnit("InputUnits", text, out var inputEdit))
                    return false;

                record.InputUnits = inputEdit.Input;
                record.Units = inputEdit.Output;
                return true;
            case "OutputUnits":
                if (!PropertyColumns.TryEditUnit("OutputUnits", text, out var outputEdit))
                    return false;

                record.Units = outputEdit.Output;
                return true;
            case "Lock":
                if (string.Equals(text, "True", StringComparison.OrdinalIgnoreCase))
                {
                    record.Locked = true;
                    return true;
                }

                if (string.Equals(text, "False", StringComparison.OrdinalIgnoreCase))
                {
                    record.Locked = false;
                    return true;
                }

                return false;
            case "Lightbulb":
                if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var input))
                    return false;

                record.Input = input;
                return true;
            case "AdvancedGroup":
                record.AdvancedGroup = text;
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
                return "Label";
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

    private sealed class DeveloperRow : IComputedRow, IPropertyFlag, INotifyPropertyChanged
    {
        private string _group = "";

        private string _name = "";

        private string _formula = "";

        private string _inputUnits = "";

        private string _result = "";

        private string _outputUnits = "";

        private string _lock = "";

        private string _lightbulb = "";

        private string _advancedGroup = "";

        public event PropertyChangedEventHandler? PropertyChanged;

        bool IPropertyFlag.RowLocked =>
            string.Equals(Lock, "True", StringComparison.OrdinalIgnoreCase);

        bool IPropertyFlag.RowLit => PropertyColumns.Lit(Lightbulb);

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
            get => _inputUnits;
            set => Set(ref _inputUnits, value, nameof(InputUnits));
        }

        public string Result
        {
            get => _result;
            set => Set(ref _result, value, nameof(Result));
        }

        public string OutputUnits
        {
            get => _outputUnits;
            set => Set(ref _outputUnits, value, nameof(OutputUnits));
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

        public string OriginLabel { get; set; } = "";

        public string Type { get; set; } = "";

        public int DecimalPlaces { get; set; }

        public int Hidden { get; set; }

        private void Set(ref string field, string value, string name)
        {
            if (string.Equals(field, value, StringComparison.Ordinal))
                return;

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
