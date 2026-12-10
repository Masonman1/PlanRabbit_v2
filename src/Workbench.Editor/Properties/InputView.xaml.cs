using System.Collections.ObjectModel;
using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Workbench.Data;
using Workbench.Domain;
using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.Grid.Helpers;

namespace Workbench.Editor;

public partial class InputView : UserControl
{
    private readonly Dictionary<string, Draft> _draft = new(StringComparer.Ordinal);

    private readonly HashSet<string> _unheld = new(StringComparer.Ordinal);

    private ObservableCollection<AdvancedTree.AdvancedRow>? _rows;

    private GeometryPrimitive.Target _target = GeometryPrimitive.Target.Empty;

    private string _folder = "";

    private Func<string, PropertyValue, bool>? _note;

    private bool _loaded;

    public InputView()
    {
        InitializeComponent();
        InputGrid.CurrentCellValidating += CellValidating;
    }

    internal void Commit()
    {
        InputGrid.SelectionController?.CurrentCellManager?.EndEdit(true);
    }

    internal readonly struct InputKey
    {
        internal InputKey(string key, PropertyTarget target)
        {
            Key = key ?? "";
            Target = target ?? throw new ArgumentNullException(nameof(target));
        }

        internal string Key { get; }

        internal PropertyTarget Target { get; }
    }

    internal void Show(
        IReadOnlyList<InputKey> keys,
        ObservableCollection<AdvancedTree.AdvancedRow> rows,
        GeometryPrimitive.Target target,
        string? jobFolder,
        Func<string, PropertyValue, bool>? note)
    {
        _note = note;
        _rows = rows;
        _target = target;
        _folder = jobFolder ?? "";
        if (!_loaded)
        {
            Load(keys, rows);
            _loaded = true;
        }

        InputGrid.ItemsSource = rows;
        InputGrid.Compute(target, _folder, rows);
    }

    internal void WriteInstance()
    {
        if (_unheld.Count == 0)
            return;

        var store = new PropertyStore();
        foreach (var key in _unheld)
        {
            if (HeldBack(key) || !_draft.TryGetValue(key, out var draft))
                continue;

            if (draft.Target.Level != PropertyLevel.Instance)
                continue;

            var row = Find(_rows, key);
            var value = row is null ? draft.Value : PropertyRowValue.From(draft.Value, row);
            if (store.WriteInstance(draft.Target, key, value) != 1)
                throw new InvalidOperationException("The value was not saved.");
        }
    }

    private void Load(IReadOnlyList<InputKey>? keys, ObservableCollection<AdvancedTree.AdvancedRow> rows)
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

            try
            {
                var stored = store.Read(call.Target, call.Key);
                if (stored is null)
                    continue;

                Apply(row, stored);
                _draft[call.Key] = new Draft(call.Target, PropertyRowValue.From(stored, row));
            }
            catch (Exception error) when (Fault(error))
            {
            }
        }
    }

    private static void Apply(AdvancedTree.AdvancedRow row, PropertyValue stored)
    {
        if (string.Equals(row.Formula ?? "", stored.Formula ?? "", StringComparison.Ordinal))
            row.Formula = stored.Formula ?? "";

        if (string.Equals(row.StoredInputUnits ?? "", stored.InputUnits ?? "", StringComparison.Ordinal)
            && string.Equals(row.StoredOutputUnits ?? "", stored.Units ?? "", StringComparison.Ordinal))
            row.KeepUnits(stored.InputUnits, stored.Units);

        if (string.Equals(row.Type ?? "", stored.Type ?? "", StringComparison.Ordinal))
            row.Type = stored.Type ?? "";

        if (row.DecimalPlaces == stored.DecimalPlaces)
            row.DecimalPlaces = stored.DecimalPlaces;
    }

    private void NoteRow(AdvancedTree.AdvancedRow row)
    {
        var key = KeyOf(row);
        if (key.Length == 0 || HeldBack(key) || !_draft.TryGetValue(key, out var draft))
            return;

        draft.Value = PropertyRowValue.From(draft.Value, row);
        if (draft.Target.Level != PropertyLevel.Instance)
            return;

        if (_note is null || !_note(key, draft.Value))
            _unheld.Add(key);
    }

    private void CellBegin(object sender, CurrentCellBeginEditEventArgs e)
    {
        var row = InputGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as AdvancedTree.AdvancedRow;
        var column = e.Column?.MappingName ?? "";
        InputGrid.Session.Clear();
        if (row is null || GeometryPrimitive.Is(row.Name) || ColumnOf(column).Length == 0)
        {
            e.Cancel = true;
            return;
        }

        InputGrid.Session.Begin(
            row,
            column,
            ValueOf(row, column),
            row.Name ?? "",
            "",
            "",
            "",
            CellEdit.Bag.None);
        if (column == "Result")
            InputGrid.Dispatcher.BeginInvoke(() => ShowFormula(row), DispatcherPriority.Loaded);
    }

    private void CellValidating(object? sender, CurrentCellValidatingEventArgs e)
    {
        InputGrid.Session.Note(e.NewValue?.ToString() ?? "", e.Column?.MappingName ?? "");
    }

    private void CellEnd(object sender, CurrentCellEndEditEventArgs e)
    {
        var session = InputGrid.Session;
        var row = session.Row as AdvancedTree.AdvancedRow
            ?? InputGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as AdvancedTree.AdvancedRow;
        var column = session.Column;
        var text = session.Typed ?? (row is null ? null : ValueOf(row, column));
        var origin = session.Origin;
        var open = session.Open;
        var rowIndex = e.RowColumnIndex.RowIndex;
        session.Clear();
        if (!open || row is null || text is null || ColumnOf(column).Length == 0)
            return;

        if (column == "Name")
            text = text.Trim();

        if (column == "Name" && text.Length == 0)
        {
            Restore(row, column, origin, rowIndex);
            return;
        }

        if (string.Equals(text, origin, StringComparison.Ordinal))
        {
            Assign(row, column, origin);
            InputGrid.UpdateDataRow(rowIndex);
            InputGrid.Compute(_target, _folder);
            return;
        }

        if (Refused(row, column))
        {
            Restore(row, column, origin, rowIndex);
            return;
        }

        Assign(row, column, text);
        InputGrid.Compute(_target, _folder);
        InputGrid.UpdateDataRow(rowIndex);
        NoteRow(row);
    }

    private void Restore(AdvancedTree.AdvancedRow row, string column, string origin, int rowIndex)
    {
        Assign(row, column, origin);
        InputGrid.UpdateDataRow(rowIndex);
        InputGrid.Compute(_target, _folder);
        var owner = Window.GetWindow(this);
        if (owner is null)
            MessageBox.Show("The value was not saved.", "Input", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            MessageBox.Show(owner, "The value was not saved.", "Input", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private bool Refused(AdvancedTree.AdvancedRow row, string column)
    {
        var key = KeyOf(row);
        if (key.Length == 0 || !_draft.TryGetValue(key, out var draft))
            return false;

        if (draft.Target.Level != PropertyLevel.Instance)
            return false;

        if (column == "Name")
            return true;

        return HeldBack(key);
    }

    private static string ColumnOf(string column)
    {
        return column is "Name" or "Result" or "OutputUnits" ? column : "";
    }

    private static string ValueOf(AdvancedTree.AdvancedRow row, string column)
    {
        return column switch
        {
            "Name" => row.Name ?? "",
            "Result" => row.Formula ?? "",
            "OutputUnits" => row.OutputUnits ?? "",
            _ => ""
        };
    }

    private static void Assign(AdvancedTree.AdvancedRow row, string column, string value)
    {
        switch (column)
        {
            case "Name":
                row.Name = value;
                break;
            case "Result":
                row.Formula = value;
                break;
            case "OutputUnits":
                row.OutputUnits = value;
                break;
        }
    }

    private void ShowFormula(AdvancedTree.AdvancedRow row)
    {
        var editor = EditBox(InputGrid);
        if (editor is null)
            return;

        var formula = row.Formula ?? "";
        if (string.Equals(editor.Text, formula, StringComparison.Ordinal))
            return;

        editor.Text = formula;
    }

    private static TextBox? EditBox(DependencyObject root)
    {
        if (root is TextBox box && box.IsVisible)
            return box;

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var found = EditBox(VisualTreeHelper.GetChild(root, i));
            if (found is not null)
                return found;
        }

        return null;
    }

    private static AdvancedTree.AdvancedRow? Find(ObservableCollection<AdvancedTree.AdvancedRow>? rows, string key)
    {
        if (rows is null)
            return null;

        foreach (var row in rows)
        {
            if (string.Equals(KeyOf(row), key, StringComparison.Ordinal))
                return row;
        }

        return null;
    }

    private static string KeyOf(AdvancedTree.AdvancedRow row)
    {
        var origin = row.OriginName ?? "";
        if (origin.Length > 0)
            return origin;

        return row.Name ?? "";
    }

    private static bool HeldBack(string key)
    {
        return string.Equals(key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal)
            || GeometryPrimitive.Is(key);
    }

    private static bool Fault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
    }

    private sealed class Draft
    {
        internal Draft(PropertyTarget target, PropertyValue value)
        {
            Target = target;
            Value = value;
        }

        internal PropertyTarget Target { get; }

        internal PropertyValue Value { get; set; }
    }
}
