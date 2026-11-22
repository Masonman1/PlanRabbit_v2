using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.TreeGrid;
using Workbench.Data;

namespace Workbench.Editor;

public partial class AdvancedTree
{
    private PropertyNode? _editNode;

    private string _editMap = "";

    private string _origin = "";

    private int _lockQuiet;

    private void ApplyColumns()
    {
        PropertyTree.Columns.Add(Text("Label", "Label", true, 140));
        PropertyTree.Columns.Add(Text("Type", "ValueType", true, 100));
        PropertyTree.Columns.Add(Text("Formula", "Formula", true, 180));
        PropertyTree.Columns.Add(Text("Input Units", "InputUnit", true, 110));
        PropertyTree.Columns.Add(Text("Output Units", "OutputUnit", true, 120));
        PropertyTree.Columns.Add(new TreeGridCheckBoxColumn
        {
            HeaderText = "Lock",
            MappingName = "Locked",
            AllowEditing = true,
            IsReadOnly = false,
            AllowSorting = false,
            Width = 70
        });
        PropertyTree.Columns.Add(Text("Result", "Result", false, 90));
        PropertyTree.CurrentCellBeginEdit += CellBegin;
        PropertyTree.CurrentCellEndEdit += CellEnd;
        PropertyTree.CurrentCellValueChanged += CellValueChanged;
        PropertyTree.CellDoubleTapped += FormulaDoubleClick;
    }

    private void FormulaDoubleClick(object? sender, TreeGridCellDoubleTappedEventArgs e)
    {
        if (!string.Equals(e.Column?.MappingName, "Formula", StringComparison.Ordinal))
            return;

        if (e.Node?.Item is not PropertyNode node || node.IsCategory)
            return;

        var origin = node.Formula ?? "";
        if (!FormulaEditor.TryEdit(
                Window.GetWindow(this),
                node.Label ?? "",
                origin,
                text => FormulaResult(node, text),
                out var next))
            return;

        if (string.Equals(next, origin, StringComparison.Ordinal))
            return;

        node.Formula = next;
        if (!CommitFormula(node))
        {
            node.Formula = origin;
            node.Result = DisplayResult(node);
            return;
        }

        foreach (var row in _properties)
            row.Result = DisplayResult(row);
    }

    private string FormulaResult(PropertyNode node, string formula)
    {
        if (TryEvaluate(formula, out var result))
            return result.ToString("0.########", CultureInfo.InvariantCulture);

        if (string.Equals(node.Key, AppCatalog.LinearTotalKey, StringComparison.Ordinal))
            return "0";

        return "";
    }

    private static TreeGridTextColumn Text(string header, string map, bool edit, double width)
    {
        return new TreeGridTextColumn
        {
            HeaderText = header,
            MappingName = map,
            AllowEditing = edit,
            IsReadOnly = !edit,
            AllowSorting = false,
            Width = width
        };
    }

    private void CellBegin(object sender, TreeGridCurrentCellBeginEditEventArgs e)
    {
        var node = NodeAt(e.RowColumnIndex.RowIndex) ?? PropertyTree.SelectedItem as PropertyNode;
        var map = e.Column?.MappingName ?? "";
        if (node is null || !CanEdit(node, map))
        {
            e.Cancel = true;
            return;
        }

        _editNode = node;
        _editMap = map;
        _origin = Read(node, map);
    }

    private void CellEnd(object sender, CurrentCellEndEditEventArgs e)
    {
        var node = _editNode;
        var map = _editMap;
        var origin = _origin;
        _editNode = null;
        _editMap = "";
        if (node is null || map.Length == 0)
            return;

        Dispatcher.BeginInvoke(
            new Action(() => FinishEdit(node, map, origin)),
            DispatcherPriority.Background);
    }

    private void FinishEdit(PropertyNode node, string map, string origin)
    {
        var current = Read(node, map);
        if (string.Equals(current, origin, StringComparison.Ordinal))
            return;

        if (!Commit(node, map, origin))
            Write(node, map, origin);
    }

    private bool Commit(PropertyNode node, string map, string origin)
    {
        switch (map)
        {
            case "Label":
                return CommitLabel(node, origin);
            case "ValueType":
                return CommitKey(node);
            case "InputUnit":
            case "OutputUnit":
                return CommitUnits(node, map);
            case "Locked":
                return CommitLocked(node);
            default:
                return false;
        }
    }

    private void CellValueChanged(object? sender, TreeGridCurrentCellValueChangedEventArgs e)
    {
        if (_lockQuiet > 0 || (e.Column?.MappingName ?? "") != "Locked")
            return;

        var node = NodeAt(e.RowColumnIndex.RowIndex) ?? LockNode(e.Record);
        if (node is null)
            return;

        Dispatcher.BeginInvoke(new Action(() => FinishLock(node)), DispatcherPriority.Background);
    }

    private static PropertyNode? LockNode(object? record)
    {
        if (record is PropertyNode node)
            return node;

        if (record is TreeNode tree)
            return tree.Item as PropertyNode;

        return null;
    }

    private void FinishLock(PropertyNode node)
    {
        if (_lockQuiet > 0)
            return;

        var locked = node.Locked;
        if (CommitLocked(node))
            return;

        _lockQuiet++;
        node.Locked = !locked;
        _lockQuiet--;
    }

    private bool CommitLabel(PropertyNode node, string origin)
    {
        var next = (node.Label ?? "").Trim();
        if (next.Length == 0)
        {
            node.Label = origin;
            MessageBox.Show(Window.GetWindow(this), "A label is required.", "Advanced");
            return true;
        }

        if (string.Equals(next, origin, StringComparison.Ordinal))
        {
            node.Label = next;
            return true;
        }

        if (LabelTaken(next, node.Key))
        {
            node.Label = origin;
            MessageBox.Show(Window.GetWindow(this), "That label is already used.", "Advanced");
            return true;
        }

        node.Label = next;
        if (!CommitKey(node))
            return false;

        if (Catalog(() =>
            {
                new AppCatalog().RewritePropertyLabel(origin, next);
                return true;
            }))
        {
            var formulas = ReadFormulas();
            foreach (var row in _properties)
            {
                if (formulas.TryGetValue(row.Key, out var expression))
                    row.Formula = expression;
            }
        }

        return true;
    }

    private bool LabelTaken(string label, string exceptKey)
    {
        try
        {
            return FindLabel(label, exceptKey);
        }
        catch (Exception error) when (CatalogFault(error))
        {
            return true;
        }
    }

    private static bool FindLabel(string label, string exceptKey)
    {
        foreach (var row in new AppCatalog().ReadProperties())
        {
            if (row is null || string.IsNullOrEmpty(row.Key))
                continue;

            if (string.Equals(row.Key, exceptKey, StringComparison.Ordinal))
                continue;

            if (string.Equals((row.Label ?? "").Trim(), label, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private bool CommitKey(PropertyNode node)
    {
        if (!Store(node, row =>
            {
                row.Label = node.Label ?? "";
                row.ValueType = node.ValueType ?? "";
            }))
            return false;

        Push(node);
        return true;
    }

    private bool CommitFormula(PropertyNode node)
    {
        if (!Store(node, row => row.Formula = node.Formula ?? ""))
            return false;

        node.Result = DisplayResult(node);
        Push(node);
        return true;
    }

    private bool CommitUnits(PropertyNode node, string map)
    {
        var units = string.Equals(map, "OutputUnit", StringComparison.Ordinal)
            ? node.OutputUnit ?? ""
            : node.InputUnit ?? "";
        if (!Store(node, row => row.Units = units))
            return false;

        node.InputUnit = units;
        node.OutputUnit = units;
        Push(node);
        return true;
    }

    private bool CommitLocked(PropertyNode node)
    {
        if (node.IsCategory)
        {
            if (!Catalog(() => new AppCatalog().WritePropertyLayerLock(node.Name ?? "", node.Locked)))
                return false;

            _lockQuiet++;
            if (node.Children is not null)
            {
                foreach (var child in node.Children)
                    child.Locked = node.Locked;
            }

            _lockQuiet--;
            Push(node);
            return true;
        }

        if (!Store(node, row => row.Locked = node.Locked))
            return false;

        HoldCategoryLock(node);
        Push(node);
        return true;
    }

    private bool Store(PropertyNode node, Action<PropertyRecord> change)
    {
        return Catalog(() =>
        {
            var catalog = new AppCatalog();
            PropertyRecord? stored = null;
            foreach (var row in catalog.ReadProperties())
            {
                if (row is null || !string.Equals(row.Key, node.Key, StringComparison.Ordinal))
                    continue;

                stored = row;
                break;
            }

            if (stored is null)
                return false;

            change(stored);
            return catalog.WritePropertyRow(node.Key, stored);
        });
    }

    private void HoldCategoryLock(PropertyNode node)
    {
        foreach (var parent in _roots)
        {
            if (parent.Children is null)
                continue;

            var holds = false;
            var allLocked = true;
            foreach (var child in parent.Children)
            {
                if (ReferenceEquals(child, node))
                    holds = true;

                if (!child.Locked)
                    allLocked = false;
            }

            if (!holds)
                continue;

            _lockQuiet++;
            parent.Locked = allLocked;
            _lockQuiet--;
            return;
        }
    }

    private static bool CanEdit(PropertyNode node, string map)
    {
        if (map == "Locked")
            return true;

        if (node.IsCategory)
            return false;

        return map is "Label" or "ValueType" or "InputUnit" or "OutputUnit";
    }

    private PropertyNode? NodeAt(int rowIndex)
    {
        var treeNode = TreeGridIndexResolver.GetNodeAtRowIndex(PropertyTree, rowIndex);
        return treeNode?.Item as PropertyNode;
    }

    private static string Read(PropertyNode node, string map)
    {
        return map switch
        {
            "Label" => node.Label ?? "",
            "ValueType" => node.ValueType ?? "",
            "InputUnit" => node.InputUnit ?? "",
            "OutputUnit" => node.OutputUnit ?? "",
            "Locked" => node.Locked ? "1" : "0",
            _ => ""
        };
    }

    private static void Write(PropertyNode node, string map, string value)
    {
        switch (map)
        {
            case "Label":
                node.Label = value;
                break;
            case "ValueType":
                node.ValueType = value;
                break;
            case "InputUnit":
                node.InputUnit = value;
                break;
            case "OutputUnit":
                node.OutputUnit = value;
                break;
            case "Locked":
                node.Locked = value == "1";
                break;
        }
    }
}
