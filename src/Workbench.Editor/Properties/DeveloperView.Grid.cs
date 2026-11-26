using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using Syncfusion.Data;
using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.Grid.Helpers;
using Syncfusion.UI.Xaml.ScrollAxis;
using Workbench.Data;

namespace Workbench.Editor;

public partial class DeveloperView
{
    private bool _writingLayerProperty;

    private bool _lockQueued;

    private LayerSnapshot? _layerEdit;

    private LayerRow? _layerEditing;

    private string _layerMap = "";

    private string? _formulaTyped;

    private readonly ObservableCollection<string> _advancedGroups = new();

    private static readonly string[] PrimitiveOrders = { "25", "26", "27" };

    private static readonly IComparer<object> GroupRanks = new GroupKeyOrder();

    protected override void OnInitialized(EventArgs e)
    {
        base.OnInitialized(e);
        if (LayerPropertyGrid.GroupColumnDescriptions.Count > 0)
            LayerPropertyGrid.GroupColumnDescriptions[0].Comparer = GroupRanks;

        LayerPropertyGrid.CurrentCellValidating += LayerFormulaValidating;
        LayerPropertyGrid.CellCommitted += LayerCellEnding;
        LayerPropertyGrid.RowDragDropController.Drop += LayerRowDrop;
    }

    private void AddLayerPropertyClick(object sender, RoutedEventArgs e)
    {
        if (!AskProperty(out var name, out var group))
            return;

        string? added = null;
        var saved = Catalog(() =>
        {
            added = new AppCatalog().AddPropertyRow(name, group, catalog: true);
            return added is not null;
        });
        if (!saved || added is null)
            return;

        LoadLayerProperties(added);
    }

    private bool AskProperty(out string name, out string group)
    {
        name = "";
        group = "";
        var nameCaption = new TextBlock
        {
            Text = "Name",
            Margin = new Thickness(12, 12, 12, 0)
        };
        var nameBox = new TextBox
        {
            MinWidth = 280,
            Margin = new Thickness(12, 8, 12, 0)
        };
        var groupCaption = new TextBlock
        {
            Text = "Group",
            Margin = new Thickness(12, 12, 12, 0)
        };
        var groupBox = new ComboBox
        {
            MinWidth = 280,
            Margin = new Thickness(12, 8, 12, 12),
            ItemsSource = Groups
        };
        var accept = new Button
        {
            Content = "OK",
            Width = 72,
            Margin = new Thickness(0, 0, 8, 0),
            IsDefault = true
        };
        var cancel = new Button
        {
            Content = "Cancel",
            Width = 72,
            IsCancel = true
        };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12, 0, 12, 12)
        };
        buttons.Children.Add(accept);
        buttons.Children.Add(cancel);
        var panel = new StackPanel();
        panel.Children.Add(nameCaption);
        panel.Children.Add(nameBox);
        panel.Children.Add(groupCaption);
        panel.Children.Add(groupBox);
        panel.Children.Add(buttons);
        var dialog = new Window
        {
            Title = "Add",
            Content = panel,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false
        };
        var owner = Window.GetWindow(this);
        if (owner is not null)
            dialog.Owner = owner;

        var entered = "";
        var selected = "";
        accept.Click += (_, _) =>
        {
            if (groupBox.SelectedItem is not string picked)
                return;

            entered = nameBox.Text ?? "";
            selected = picked;
            dialog.DialogResult = true;
        };
        dialog.Loaded += (_, _) => nameBox.Focus();
        if (dialog.ShowDialog() != true)
            return false;

        name = entered;
        group = selected;
        return true;
    }

    private void DeleteLayerPropertyClick(object sender, RoutedEventArgs e)
    {
        if (LayerPropertyGrid.SelectedItem is not LayerRow row)
            return;

        if (SystemRow(row) || row.Locked || !Catalog(() => new AppCatalog().DeletePropertyRow(row.Group, row.StoredKey)))
        {
            Tell("This property cannot be deleted.");
            LoadLayerProperties(null);
            return;
        }

        LoadLayerProperties(null);
    }

    private void LayerRowDrop(object? sender, GridRowDropEventArgs e)
    {
        var source = AsRow(e.DraggingRecords is { Count: > 0 } ? e.DraggingRecords[0] : null);
        var target = AsRow(e.TargetRecord);
        if (source is null || target is null || ReferenceEquals(source, target)
            || e.DropPosition == DropPosition.None
            || !string.Equals(source.Group, target.Group, StringComparison.Ordinal))
        {
            e.Handled = true;
            return;
        }

        e.Handled = true;
        ReorderLayerGroup(source, target, e.DropPosition);
    }

    private void ReorderLayerGroup(LayerRow source, LayerRow target, DropPosition position)
    {
        var rows = RowsInGroup(source.Group);
        if (!rows.Remove(source))
            return;

        var insert = rows.IndexOf(target);
        if (insert < 0)
            return;

        if (position == DropPosition.DropBelow)
            insert++;

        rows.Insert(insert, source);
        var changed = false;
        _writingLayerProperty = true;
        try
        {
            for (var i = 0; i < rows.Count; i++)
            {
                var next = i.ToString(CultureInfo.InvariantCulture);
                if (string.Equals(rows[i].OrderIndex, next, StringComparison.Ordinal))
                    continue;

                rows[i].OrderIndex = next;
                changed = true;
            }
        }
        finally
        {
            _writingLayerProperty = false;
        }

        if (!changed)
            return;

        if (!SaveGroupOrder(rows))
        {
            LoadLayerProperties(source.StoredKey);
            return;
        }

        ArrangeRows();
        LayerPropertyGrid.SelectedItem = source;
        ScrollTo(source);
    }

    private List<LayerRow> RowsInGroup(string? group)
    {
        var rows = new List<LayerRow>();
        if (LayerPropertyGrid.ItemsSource is not IEnumerable source)
            return rows;

        foreach (var item in source)
        {
            if (item is LayerRow row && string.Equals(row.Group, group, StringComparison.Ordinal))
                rows.Add(row);
        }

        rows.Sort((left, right) => GroupOrder.Instance.Compare(left, right));
        return rows;
    }

    private LayerRow? AsRow(object? value)
    {
        switch (value)
        {
            case LayerRow row:
                return row;
            case RecordEntry entry:
                return entry.Data as LayerRow;
            case int index:
                return RowAtIndex(index);
            default:
                return null;
        }
    }

    private LayerRow? RowAtIndex(int index)
    {
        if (index < 0)
            return null;

        if (LayerPropertyGrid.View is CollectionViewAdv view && index < view.Records.Count)
        {
            var item = view.Records.GetItemAt(index);
            var row = item as LayerRow ?? (item as RecordEntry)?.Data as LayerRow;
            if (row is not null)
                return row;
        }

        if (LayerPropertyGrid.ItemsSource is IList source && index < source.Count)
            return source[index] as LayerRow;

        return null;
    }

    private void ArrangeRows()
    {
        if (LayerPropertyGrid.ItemsSource is not ObservableCollection<LayerRow> rows)
            return;

        var sorted = rows.ToList();
        sorted.Sort((left, right) => GroupOrder.Instance.Compare(left, right));
        for (var i = 0; i < sorted.Count; i++)
        {
            var at = rows.IndexOf(sorted[i]);
            if (at != i)
                rows.Move(at, i);
        }

        if (LayerPropertyGrid.View is CollectionViewAdv view)
            view.Refresh();
    }

    private void ScrollTo(LayerRow row)
    {
        RevealGroup(row);
        LayerPropertyGrid.UpdateLayout();
        var index = LayerPropertyGrid.ResolveToRowIndex(row);
        if (index < 0)
            return;

        LayerPropertyGrid.ScrollInView(new RowColumnIndex(index, 0));
    }

    private void RevealGroup(LayerRow row)
    {
        if (LayerPropertyGrid.View is not CollectionViewAdv view)
            return;

        foreach (var entry in view.Groups)
        {
            if (entry is not Group group)
                continue;

            if (!string.Equals(group.Key as string, row.Group, StringComparison.Ordinal))
                continue;

            if (!group.IsExpanded)
                LayerPropertyGrid.ExpandGroup(group);

            return;
        }
    }

    private bool SaveGroupOrder(IReadOnlyList<LayerRow> rows)
    {
        var properties = new List<PropertyRecord>();
        var primitives = new List<PrimitiveDisplay>();
        foreach (var row in rows)
        {
            TryInt(row.OrderIndex, out var order);
            if (SystemRow(row))
            {
                primitives.Add(new PrimitiveDisplay
                {
                    Label = row.StoredKey,
                    Group = row.Group ?? "",
                    AdvancedGroup = row.AdvancedGroup ?? "",
                    OrderIndex = order
                });
                continue;
            }

            var record = row.ToRecord();
            record.Label = row.StoredKey;
            record.Group = row.Group ?? "";
            record.OrderIndex = order;
            properties.Add(record);
        }

        return Catalog(() => new AppCatalog().WriteGroupOrder(properties, primitives));
    }

    private static bool DisplayField(string? map)
    {
        return map == "Group" || map == "AdvancedGroup" || map == "OrderIndex";
    }

    private void LayerCellBeginning(object sender, CurrentCellBeginEditEventArgs e)
    {
        var row = LayerRowAt(e.RowColumnIndex.RowIndex);
        var map = e.Column?.MappingName ?? "";
        if (row is null || (SystemRow(row) && !DisplayField(map)) || (map == "PropertyKey" && row.Locked))
        {
            e.Cancel = true;
            return;
        }

        _layerEditing = row;
        _layerMap = map;
        _layerEdit = LayerSnapshot.Capture(row);
    }

    private void LayerCellEnding(object? sender, CurrentCellEndEditEventArgs e)
    {
        if (_writingLayerProperty)
            return;

        var row = _layerEditing ?? LayerRowAt(e.RowColumnIndex.RowIndex);
        var edit = _layerEdit;
        var map = _layerMap;
        _layerEditing = null;
        _layerEdit = null;
        _layerMap = "";
        if (row is null || edit is null || map.Length == 0 || map == "Locked")
            return;

        var formula = map == "Formula" ? _formulaTyped : null;
        if (map == "Formula")
            _formulaTyped = null;

        Dispatcher.BeginInvoke(
            new Action(() => ApplyLayerProperty(map, row, edit, formula)),
            System.Windows.Threading.DispatcherPriority.Background);
    }

    private void LayerFormulaValidating(object? sender, CurrentCellValidatingEventArgs e)
    {
        if (e.Column?.MappingName != "Formula")
            return;

        _formulaTyped = e.NewValue?.ToString() ?? "";
    }

    private LayerRow? LayerRowAt(int rowIndex)
    {
        return LayerPropertyGrid.GetRecordAtRowIndex(rowIndex) as LayerRow;
    }

    private void ApplyLayerProperty(string map, LayerRow row, LayerSnapshot edit, string? formula)
    {
        _writingLayerProperty = true;
        try
        {
            if (map == "PropertyKey")
                row.PropertyKey = (row.PropertyKey ?? "").Trim();

            if (map == "AdvancedGroup")
                KeepAdvancedGroup(row.AdvancedGroup ?? "");

            if (!TryInt(row.Input, out var input) || !TryInt(row.OrderIndex, out var order))
            {
                edit.Restore(row);
                return;
            }

            row.Input = input.ToString(CultureInfo.InvariantCulture);
            row.OrderIndex = order.ToString(CultureInfo.InvariantCulture);
            if (map == "Formula" && formula is not null)
                row.Formula = formula;

            var renamed = !string.Equals(edit.PropertyKey, row.PropertyKey, StringComparison.Ordinal);
            var groupChanged = !string.Equals(edit.Group, row.Group, StringComparison.Ordinal);
            var orderChanged = !string.Equals(edit.OrderIndex, row.OrderIndex, StringComparison.Ordinal);
            var saved = SystemRow(row)
                ? Catalog(() => new AppCatalog().WritePrimitiveDisplay(
                    row.StoredKey,
                    row.Group ?? "",
                    row.AdvancedGroup ?? "",
                    order))
                : Catalog(() => new AppCatalog().WritePropertyRow(edit.StoredKey, row.ToRecord(), edit.Group));
            if (saved && renamed)
                row.StoredKey = row.PropertyKey;

            if (!saved)
            {
                edit.Restore(row);
                Tell(edit.Locked && renamed
                    ? "This property cannot be renamed."
                    : renamed
                        ? "That name is already used."
                        : "The property could not be saved.");
                return;
            }

            if (!groupChanged && !orderChanged)
                return;

            var moved = row;
            Dispatcher.BeginInvoke(
                new Action(() =>
                {
                    ArrangeRows();
                    if (!groupChanged)
                        return;

                    LayerPropertyGrid.UpdateLayout();
                    if (RowShown(moved))
                        return;

                    LayerPropertyGrid.SelectedItem = moved;
                    ScrollTo(moved);
                }),
                System.Windows.Threading.DispatcherPriority.Loaded);
        }
        finally
        {
            _writingLayerProperty = false;
        }
    }

    private bool RowShown(LayerRow row)
    {
        var index = LayerPropertyGrid.ResolveToRowIndex(row);
        if (index < 0)
            return false;

        var container = LayerPropertyGrid.GetVisualContainer();
        return container is not null && container.ScrollRows.IsLineVisible(index);
    }

    private void LoadLayerProperties(string? selectKey)
    {
        var displays = ReadPrimitiveDisplays();
        var rows = new List<LayerRow>();
        foreach (var record in ReadRows())
        {
            if (AppCatalog.IsPrimitiveLabel(record.Label))
                continue;

            var row = LayerRow.From(record);
            row.PropertyChanged += RowChanged;
            rows.Add(row);
        }

        for (var i = 0; i < AppCatalog.PrimitiveLabels.Length; i++)
            AddSystemPrimitive(rows, AppCatalog.PrimitiveLabels[i], PrimitiveOrders[i], displays);

        rows.Sort((left, right) => GroupOrder.Instance.Compare(left, right));
        ShowAdvancedGroups(rows);
        LayerPropertyGrid.ItemsSource = new ObservableCollection<LayerRow>(rows);
        if (selectKey is null)
            return;

        foreach (var row in rows)
        {
            if (!string.Equals(row.StoredKey, selectKey, StringComparison.Ordinal))
                continue;

            LayerPropertyGrid.SelectedItem = row;
            ScrollTo(row);
            return;
        }
    }

    private void AddSystemPrimitive(
        List<LayerRow> rows,
        string key,
        string order,
        IReadOnlyDictionary<string, PrimitiveDisplay> displays)
    {
        foreach (var row in rows)
        {
            if (string.Equals(row.StoredKey, key, StringComparison.Ordinal))
                return;
        }

        var group = "_Takeoff Item";
        var advanced = "Takeoff Data";
        if (displays.TryGetValue(key, out var stored))
        {
            group = stored.Group ?? "";
            advanced = stored.AdvancedGroup ?? "";
            order = stored.OrderIndex.ToString(CultureInfo.InvariantCulture);
        }

        var primitive = new LayerRow
        {
            StoredKey = key,
            PropertyKey = key,
            ValueType = "Number",
            Group = group,
            AdvancedGroup = advanced,
            Locked = true,
            OrderIndex = order
        };
        primitive.PropertyChanged += RowChanged;
        rows.Add(primitive);
    }

    private static Dictionary<string, PrimitiveDisplay> ReadPrimitiveDisplays()
    {
        var displays = new Dictionary<string, PrimitiveDisplay>(StringComparer.Ordinal);
        try
        {
            foreach (var row in new AppCatalog().ReadPrimitiveDisplays())
            {
                if (string.IsNullOrEmpty(row.Label))
                    continue;

                displays[row.Label] = row;
            }
        }
        catch (Exception error) when (CatalogFault(error))
        {
        }

        return displays;
    }

    private static bool SystemRow(LayerRow row)
    {
        return AppCatalog.IsPrimitiveLabel(row.StoredKey);
    }

    private static IReadOnlyList<PropertyRecord> ReadRows()
    {
        try
        {
            return new AppCatalog().ReadDefaultProperties();
        }
        catch (Exception error) when (CatalogFault(error))
        {
            return Array.Empty<PropertyRecord>();
        }
    }

    private bool OpenForEdit()
    {
        return true;
    }

    private void RowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_writingLayerProperty || _lockQueued || e.PropertyName != nameof(LayerRow.Locked))
            return;

        if (sender is not LayerRow row)
            return;

        _lockQueued = true;
        Dispatcher.BeginInvoke(
            new Action(() =>
            {
                _lockQueued = false;
                SaveLocked(row);
            }),
            System.Windows.Threading.DispatcherPriority.Background);
    }

    private void SaveLocked(LayerRow row)
    {
        if (SystemRow(row))
        {
            _writingLayerProperty = true;
            row.Locked = !row.Locked;
            _writingLayerProperty = false;
            return;
        }

        _writingLayerProperty = true;
        try
        {
            var saved = Catalog(() => new AppCatalog().WritePropertyRow(row.StoredKey, row.ToRecord(), row.Group));
            if (!saved)
                row.Locked = !row.Locked;
        }
        finally
        {
            _writingLayerProperty = false;
        }
    }

    private static bool Catalog(Func<bool> action)
    {
        try
        {
            return action();
        }
        catch (Exception error) when (CatalogFault(error))
        {
            return false;
        }
    }

    private static bool CatalogFault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException
            or OverflowException;
    }

    private void Tell(string text)
    {
        var owner = Window.GetWindow(this);
        if (owner is null)
            MessageBox.Show(text, "Developer");
        else
            MessageBox.Show(owner, text, "Developer");
    }

    private void ShowAdvancedGroups(IReadOnlyList<LayerRow> rows)
    {
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            var name = row.AdvancedGroup ?? "";
            if (name.Length == 0 || !seen.Add(name))
                continue;

            names.Add(name);
        }

        names.Sort(StringComparer.Ordinal);
        _advancedGroups.Clear();
        foreach (var name in names)
            _advancedGroups.Add(name);

        foreach (var column in LayerPropertyGrid.Columns)
        {
            if (column is not GridComboBoxColumn combo || combo.MappingName != "AdvancedGroup")
                continue;

            if (!ReferenceEquals(combo.ItemsSource, _advancedGroups))
                combo.ItemsSource = _advancedGroups;

            return;
        }
    }

    private void KeepAdvancedGroup(string name)
    {
        if (name.Length == 0)
            return;

        for (var i = 0; i < _advancedGroups.Count; i++)
        {
            if (string.Equals(_advancedGroups[i], name, StringComparison.Ordinal))
                return;
        }

        _advancedGroups.Add(name);
    }

    private static bool TryInt(string? text, out int number)
    {
        var source = (text ?? "").Trim();
        if (source.Length == 0)
        {
            number = 0;
            return true;
        }

        return int.TryParse(source, NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
    }

    public static readonly string[] Groups =
    {
        "_Item",
        "_Takeoff Item",
        "_Line",
        "_Linear",
        "_Area",
        "_Count",
        "_Assembly",
        "_Part",
        "_Job"
    };

    private sealed class GroupOrder : IComparer
    {
        public static readonly GroupOrder Instance = new();

        public int Compare(object? left, object? right)
        {
            if (left is not LayerRow a || right is not LayerRow b)
                return 0;

            var rank = GroupRankOf(a.Group).CompareTo(GroupRankOf(b.Group));
            if (rank != 0)
                return rank;

            var name = string.CompareOrdinal(a.Group, b.Group);
            if (name != 0)
                return name;

            TryInt(a.OrderIndex, out var aOrder);
            TryInt(b.OrderIndex, out var bOrder);
            var order = aOrder.CompareTo(bOrder);
            if (order != 0)
                return order;

            return string.CompareOrdinal(a.PropertyKey, b.PropertyKey);
        }
    }

    private static int GroupRankOf(string? group)
    {
        var name = group ?? "";
        for (var i = 0; i < Groups.Length; i++)
        {
            if (string.Equals(Groups[i], name, StringComparison.Ordinal))
                return i;
        }

        return Groups.Length;
    }

    private sealed class GroupKeyOrder : IComparer<object>
    {
        public int Compare(object? left, object? right)
        {
            var rank = GroupRankOf(Name(left)).CompareTo(GroupRankOf(Name(right)));
            if (rank != 0)
                return rank;

            return string.CompareOrdinal(Name(left), Name(right));
        }

        private static string Name(object? value)
        {
            switch (value)
            {
                case string text:
                    return text;
                case LayerRow row:
                    return row.Group ?? "";
                case Group group:
                    return Name(group.Key);
                default:
                    return "";
            }
        }
    }

    private sealed class LayerSnapshot
    {
        public string StoredKey { get; private init; } = "";

        public string PropertyKey { get; private init; } = "";

        public string ValueType { get; private init; } = "";

        public string Group { get; private init; } = "";

        public string AdvancedGroup { get; private init; } = "";

        public string Formula { get; private init; } = "";

        public string Input { get; private init; } = "";

        public string InputCondition { get; private init; } = "";

        public string Units { get; private init; } = "";

        public string OrderIndex { get; private init; } = "";

        public bool Locked { get; private init; }

        public string FormPlacement { get; private init; } = "";

        public static LayerSnapshot Capture(LayerRow row)
        {
            return new LayerSnapshot
            {
                StoredKey = row.StoredKey,
                PropertyKey = row.PropertyKey,
                ValueType = row.ValueType,
                Group = row.Group,
                AdvancedGroup = row.AdvancedGroup,
                Formula = row.Formula,
                Input = row.Input,
                InputCondition = row.InputCondition,
                Units = row.Units,
                OrderIndex = row.OrderIndex,
                Locked = row.Locked,
                FormPlacement = row.FormPlacement
            };
        }

        public void Restore(LayerRow row)
        {
            row.StoredKey = StoredKey;
            row.PropertyKey = PropertyKey;
            row.ValueType = ValueType;
            row.Group = Group;
            row.AdvancedGroup = AdvancedGroup;
            row.Formula = Formula;
            row.Input = Input;
            row.InputCondition = InputCondition;
            row.Units = Units;
            row.OrderIndex = OrderIndex;
            row.Locked = Locked;
            row.FormPlacement = FormPlacement;
        }
    }

    private sealed class LayerRow : INotifyPropertyChanged
    {
        private string _propertyKey = "";

        private string _valueType = "";

        private string _group = "";

        private string _advancedGroup = "";

        private string _formula = "";

        private string _input = "0";

        private string _inputCondition = "";

        private string _units = "";

        private string _orderIndex = "0";

        private bool _locked;

        private string _formPlacement = "";

        public event PropertyChangedEventHandler? PropertyChanged;

        public string StoredKey { get; set; } = "";

        public string PropertyKey
        {
            get => _propertyKey;
            set => Set(ref _propertyKey, value);
        }

        public string ValueType
        {
            get => _valueType;
            set => Set(ref _valueType, value);
        }

        public string Group
        {
            get => _group;
            set => Set(ref _group, value);
        }

        public string AdvancedGroup
        {
            get => _advancedGroup;
            set => Set(ref _advancedGroup, value);
        }

        public string Formula
        {
            get => _formula;
            set => Set(ref _formula, value);
        }

        public string Input
        {
            get => _input;
            set => Set(ref _input, value);
        }

        public string InputCondition
        {
            get => _inputCondition;
            set => Set(ref _inputCondition, value);
        }

        public string Units
        {
            get => _units;
            set => Set(ref _units, value);
        }

        public string OrderIndex
        {
            get => _orderIndex;
            set => Set(ref _orderIndex, value);
        }

        public bool Locked
        {
            get => _locked;
            set => Set(ref _locked, value);
        }

        public string FormPlacement
        {
            get => _formPlacement;
            set => Set(ref _formPlacement, value);
        }

        public static LayerRow From(PropertyRecord record)
        {
            return new LayerRow
            {
                StoredKey = record.Label ?? "",
                PropertyKey = record.Label ?? "",
                ValueType = record.ValueType ?? "",
                Group = record.Group ?? "",
                AdvancedGroup = record.AdvancedGroup ?? "",
                Formula = record.Formula ?? "",
                Input = record.Input.ToString(CultureInfo.InvariantCulture),
                InputCondition = record.InputCondition ?? "",
                Units = record.Units ?? "",
                OrderIndex = record.OrderIndex.ToString(CultureInfo.InvariantCulture),
                Locked = record.Locked,
                FormPlacement = record.FormPlacement ?? ""
            };
        }

        public PropertyRecord ToRecord()
        {
            TryInt(Input, out var input);
            TryInt(OrderIndex, out var order);
            return new PropertyRecord
            {
                Group = Group ?? "",
                AdvancedGroup = AdvancedGroup ?? "",
                Label = PropertyKey ?? "",
                ValueType = ValueType ?? "",
                Formula = Formula ?? "",
                Input = input,
                InputCondition = InputCondition ?? "",
                Units = Units ?? "",
                OrderIndex = order,
                Locked = Locked,
                FormPlacement = FormPlacement ?? ""
            };
        }

        private void Set(ref string field, string value, [CallerMemberName] string? property = null)
        {
            var next = value ?? "";
            if (field == next)
                return;

            field = next;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }

        private void Set(ref bool field, bool value, [CallerMemberName] string? property = null)
        {
            if (field == value)
                return;

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }
    }
}
