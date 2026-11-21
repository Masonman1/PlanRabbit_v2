using System.Windows;
using System.Windows.Threading;
using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.TreeGrid;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class AdvancedTree
{
    private PropertyNode? _editNode;

    private string _editMap = "";

    private string _origin = "";

    private int _lockQuiet;

    private void ApplyColumns()
    {
        PropertyTree.Columns.Add(Text("Name", "Name", true, 180));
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
        {
            Write(node, map, origin);
            if (map == "Formula")
                node.Result = DisplayResult(node);
        }
    }

    private bool Commit(PropertyNode node, string map, string origin)
    {
        switch (map)
        {
            case "Name":
                return CommitName(node, origin);
            case "Label":
            case "ValueType":
                return CommitKey(node);
            case "Formula":
                return CommitFormula(node);
            case "InputUnit":
            case "OutputUnit":
                return CommitUnits(node);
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

    private bool CommitName(PropertyNode node, string origin)
    {
        var next = (node.Name ?? "").Trim();
        if (next.Length == 0 || string.Equals(next, origin, StringComparison.Ordinal))
        {
            node.Name = origin;
            return true;
        }

        var saved = node.IsCategory
            ? Catalog(() => new AppCatalog().RenameCategory(origin, next))
            : Catalog(() => new AppCatalog().RenameField(node.Key, next));
        if (!saved)
        {
            node.Name = origin;
            MessageBox.Show(Window.GetWindow(this), "That name is already used.", "Advanced");
            return true;
        }

        node.Name = next;
        if (node.IsCategory)
        {
            RefreshView();
            Load("c:" + next);
            return true;
        }

        Push(node);
        return true;
    }

    private bool CommitKey(PropertyNode node)
    {
        node.Source.Label = node.Label ?? "";
        node.Source.ValueType = node.ValueType ?? "";
        if (string.IsNullOrEmpty(node.Source.Key))
            node.Source.Key = node.Key;

        if (!Catalog(() =>
            {
                new AppCatalog().SaveKey(node.Source);
                return true;
            }))
            return false;

        Push(node);
        return true;
    }

    private bool CommitFormula(PropertyNode node)
    {
        if (!Catalog(() =>
            {
                new AppCatalog().SaveDefinition(new Definition
                {
                    Key = node.Key,
                    Kind = "all",
                    Expression = node.Formula ?? ""
                });
                return true;
            }))
            return false;

        node.Result = DisplayResult(node);
        Push(node);
        return true;
    }

    private bool CommitUnits(PropertyNode node)
    {
        if (!Catalog(() =>
            {
                new AppCatalog().SaveUnits(node.Key, node.InputUnit ?? "", node.OutputUnit ?? "");
                return true;
            }))
            return false;

        Push(node);
        return true;
    }

    private bool CommitLocked(PropertyNode node)
    {
        var name = node.IsCategory ? node.Name ?? "" : node.Key;
        if (!Catalog(() =>
            {
                new AppCatalog().SaveLocked(node.IsCategory, name, node.Locked);
                return true;
            }))
            return false;

        Push(node);
        return true;
    }

    private static bool CanEdit(PropertyNode node, string map)
    {
        if (map == "Locked")
            return true;

        if (map == "Name")
            return node.CanRename;

        if (node.IsCategory)
            return false;

        return map is "Label" or "ValueType" or "Formula" or "InputUnit" or "OutputUnit";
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
            "Name" => node.Name ?? "",
            "Label" => node.Label ?? "",
            "ValueType" => node.ValueType ?? "",
            "Formula" => node.Formula ?? "",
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
            case "Name":
                node.Name = value;
                break;
            case "Label":
                node.Label = value;
                break;
            case "ValueType":
                node.ValueType = value;
                break;
            case "Formula":
                node.Formula = value;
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
