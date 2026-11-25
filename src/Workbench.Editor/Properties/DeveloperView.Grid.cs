using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Data;

namespace Workbench.Editor;

public partial class DeveloperView
{
    private bool _writingLayerProperty;

    private bool _lockQueued;

    private LayerSnapshot? _layerEdit;

    private LayerRow? _layerPress;

    private Point _layerPressPoint;

    private LayerRow? _layerDragging;

    private readonly ObservableCollection<string> _advancedGroups = new();

    private static readonly string[] PrimitiveOrders = { "25", "26", "27" };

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

    private void LayerDragPress(object sender, MouseButtonEventArgs e)
    {
        _layerPress = null;
        if (e.ChangedButton != MouseButton.Left || _layerDragging is not null)
            return;

        var source = e.OriginalSource as DependencyObject;
        if (DragBlocked(source))
            return;

        var row = RowAt(source);
        if (row is null)
            return;

        _layerPress = row;
        _layerPressPoint = e.GetPosition(LayerPropertyGrid);
    }

    private void LayerDragMove(object sender, MouseEventArgs e)
    {
        if (_layerPress is null || _layerDragging is not null)
            return;

        if (e.LeftButton != MouseButtonState.Pressed)
            return;

        var point = e.GetPosition(LayerPropertyGrid);
        if (Math.Abs(point.X - _layerPressPoint.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(point.Y - _layerPressPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        var row = _layerPress;
        _layerPress = null;
        _layerDragging = row;
        try
        {
            DragDrop.DoDragDrop(LayerPropertyGrid, row, DragDropEffects.Move);
        }
        finally
        {
            _layerDragging = null;
        }
    }

    private void LayerDragRelease(object sender, MouseButtonEventArgs e)
    {
        if (_layerDragging is null)
            _layerPress = null;
    }

    private void LayerDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DropTarget(e) is null ? DragDropEffects.None : DragDropEffects.Move;
        e.Handled = true;
    }

    private void LayerDragDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        var source = _layerDragging;
        var target = DropTarget(e);
        if (source is null || target is null || ReferenceEquals(source, target))
            return;

        ReorderLayerGroup(source, target);
    }

    private void ReorderLayerGroup(LayerRow source, LayerRow target)
    {
        if (LayerPropertyGrid.ItemsSource is not ListCollectionView view)
            return;

        if (view.IsEditingItem || view.IsAddingNew)
            view.CommitEdit();

        LayerPropertyGrid.CommitEdit(DataGridEditingUnit.Row, true);
        var rows = RowsInGroup(source.Group);
        var from = rows.IndexOf(source);
        var to = rows.IndexOf(target);
        if (from < 0 || to < 0 || from == to)
            return;

        rows.RemoveAt(from);
        rows.Insert(to, source);
        _writingLayerProperty = true;
        try
        {
            for (var i = 0; i < rows.Count; i++)
                rows[i].OrderIndex = i.ToString(CultureInfo.InvariantCulture);
        }
        finally
        {
            _writingLayerProperty = false;
        }

        if (!SaveGroupOrder(rows))
        {
            LoadLayerProperties(source.StoredKey);
            return;
        }

        view.Refresh();
        LayerPropertyGrid.SelectedItem = source;
        LayerPropertyGrid.ScrollIntoView(source);
    }

    private LayerRow? DropTarget(DragEventArgs e)
    {
        if (_layerDragging is null)
            return null;

        if (RowUnder(e) is not LayerRow hit)
            return null;

        if (!string.Equals(_layerDragging.Group, hit.Group, StringComparison.Ordinal))
            return null;

        return hit;
    }

    private List<LayerRow> RowsInGroup(string? group)
    {
        var rows = new List<LayerRow>();
        if (LayerPropertyGrid.ItemsSource is not ListCollectionView view)
            return rows;

        foreach (var item in view.SourceCollection)
        {
            if (item is LayerRow row && string.Equals(row.Group, group, StringComparison.Ordinal))
                rows.Add(row);
        }

        rows.Sort((left, right) => GroupOrder.Instance.Compare(left, right));
        return rows;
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

    private static LayerRow? RowAt(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is DataGridRow row && row.Item is LayerRow layer)
                return layer;

            source = LayerParent(source);
        }

        return null;
    }

    private LayerRow? RowUnder(DragEventArgs e)
    {
        var point = e.GetPosition(LayerPropertyGrid);
        var hit = VisualTreeHelper.HitTest(LayerPropertyGrid, point);
        return RowAt(hit?.VisualHit);
    }

    private static bool DragBlocked(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is TextBox or ComboBox or CheckBox or Button or ScrollBar or Thumb or DataGridColumnHeader)
                return true;

            if (source is DataGridRow)
                return false;

            source = LayerParent(source);
        }

        return true;
    }

    private static DependencyObject? LayerParent(DependencyObject source)
    {
        if (source is Visual)
            return VisualTreeHelper.GetParent(source);

        return LogicalTreeHelper.GetParent(source);
    }

    private static bool DisplayField(string? header)
    {
        return header == "Group" || header == "AdvancedGroup" || header == "OrderIndex";
    }

    private void LayerCellBeginning(object sender, DataGridBeginningEditEventArgs e)
    {
        if (e.Row.Item is not LayerRow row)
        {
            e.Cancel = true;
            return;
        }

        if (SystemRow(row) && !DisplayField(e.Column.Header as string))
        {
            e.Cancel = true;
            return;
        }

        if ((e.Column.Header as string) == "PropertyKey" && row.Locked)
        {
            e.Cancel = true;
            return;
        }

        _layerEdit = LayerSnapshot.Capture(row);
    }

    private void LayerCellEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (_writingLayerProperty)
            return;

        if ((e.Column.Header as string) == "Locked")
        {
            _layerEdit = null;
            return;
        }

        if (e.EditAction != DataGridEditAction.Commit || e.Row.Item is not LayerRow row || _layerEdit is null)
        {
            if (_layerEdit is not null && e.Row.Item is LayerRow cancel)
                _layerEdit.Restore(cancel);

            _layerEdit = null;
            return;
        }

        ApplyLayerProperty(e, row);
    }

    private void ApplyLayerProperty(DataGridCellEditEndingEventArgs e, LayerRow row)
    {
        var edit = _layerEdit;
        if (edit is null)
            return;

        _writingLayerProperty = true;
        try
        {
            FlushEditor(e);
            var header = e.Column.Header as string;
            if (header == "PropertyKey")
                row.PropertyKey = (row.PropertyKey ?? "").Trim();

            if (!TryInt(row.Input, out var input) || !TryInt(row.OrderIndex, out var order))
            {
                edit.Restore(row);
                e.Cancel = true;
                return;
            }

            row.Input = input.ToString(CultureInfo.InvariantCulture);
            row.OrderIndex = order.ToString(CultureInfo.InvariantCulture);
            var renamed = !string.Equals(edit.PropertyKey, row.PropertyKey, StringComparison.Ordinal);
            var groupChanged = !string.Equals(edit.Group, row.Group, StringComparison.Ordinal);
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
                e.Cancel = true;
                Tell(edit.Locked && renamed
                    ? "This property cannot be renamed."
                    : renamed
                        ? "That name is already used."
                        : "The property could not be saved.");
                return;
            }

            if (groupChanged)
            {
                var moved = row;
                Dispatcher.BeginInvoke(
                    new Action(() =>
                    {
                        LayerPropertyGrid.CommitEdit(DataGridEditingUnit.Row, true);
                        if (LayerPropertyGrid.ItemsSource is ListCollectionView view)
                            PlaceRow(view, moved);

                        LayerPropertyGrid.UpdateLayout();
                        if (RowShown(moved))
                            return;

                        LayerPropertyGrid.SelectedItem = moved;
                        LayerPropertyGrid.ScrollIntoView(moved);
                    }),
                    System.Windows.Threading.DispatcherPriority.Loaded);
            }
        }
        finally
        {
            _writingLayerProperty = false;
            _layerEdit = null;
        }
    }

    private static void PlaceRow(ListCollectionView view, LayerRow row)
    {
        if (view.IsEditingItem)
            view.CommitEdit();

        if (RowInGroup(view, row))
            return;

        view.EditItem(row);
        view.CommitEdit();
    }

    private static bool RowInGroup(ListCollectionView view, LayerRow row)
    {
        if (view.Groups is null)
            return false;

        foreach (var entry in view.Groups)
        {
            if (entry is not CollectionViewGroup group || !group.Items.Contains(row))
                continue;

            return string.Equals(group.Name as string, row.Group, StringComparison.Ordinal);
        }

        return false;
    }

    private bool RowShown(LayerRow row)
    {
        if (LayerPropertyGrid.ItemContainerGenerator.ContainerFromItem(row) is not FrameworkElement element)
            return false;

        if (!element.IsVisible || element.ActualHeight <= 0 || !LayerPropertyGrid.IsAncestorOf(element))
            return false;

        var top = element.TransformToAncestor(LayerPropertyGrid).Transform(new Point(0, 0)).Y;
        return top < LayerPropertyGrid.ActualHeight && top + element.ActualHeight > 0;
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

        var view = new ListCollectionView(rows);
        view.CustomSort = GroupOrder.Instance;
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(LayerRow.Group)));
        ShowAdvancedGroups(rows);
        LayerPropertyGrid.ItemsSource = view;
        if (selectKey is null)
            return;

        foreach (var item in LayerPropertyGrid.Items)
        {
            if (item is not LayerRow row || !string.Equals(row.StoredKey, selectKey, StringComparison.Ordinal))
                continue;

            LayerPropertyGrid.SelectedItem = row;
            LayerPropertyGrid.ScrollIntoView(row);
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

    private void FlushEditor(DataGridCellEditEndingEventArgs e)
    {
        var element = e.EditingElement as FrameworkElement ?? e.Column.GetCellContent(e.Row);
        switch (element)
        {
            case TextBox box:
                box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
                break;
            case CheckBox box:
                box.GetBindingExpression(CheckBox.IsCheckedProperty)?.UpdateSource();
                break;
            case ComboBox box:
                if ((e.Column.Header as string) == "AdvancedGroup")
                {
                    KeepAdvancedGroup(box.Text ?? "");
                    if ((box.Text ?? "").Length == 0)
                        box.SelectedItem = null;
                    else
                        box.SelectedItem = box.Text;
                }

                box.GetBindingExpression(ComboBox.SelectedItemProperty)?.UpdateSource();
                break;
        }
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
            if (column is not DataGridComboBoxColumn combo)
                continue;

            if ((combo.Header as string) != "AdvancedGroup")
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

            var rank = Rank(a.Group).CompareTo(Rank(b.Group));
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

        private static int Rank(string? group)
        {
            var name = group ?? "";
            for (var i = 0; i < Groups.Length; i++)
            {
                if (string.Equals(Groups[i], name, StringComparison.Ordinal))
                    return i;
            }

            return Groups.Length;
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
