using System.Collections;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private static void FillTemplateTree(SlotTreeView tree, IReadOnlyList<TemplateTabItemRecord> items)
    {
        var nodes = new Dictionary<string, SlotItem>(StringComparer.Ordinal);
        var rows = new List<TemplateTabItemRecord>();
        var catalog = new AppCatalog();
        foreach (var item in items)
        {
            var id = item.ToolId.Length > 0 ? item.ToolId : item.FolderId;
            if (id.Length == 0 || nodes.ContainsKey(id))
                continue;

            if (item.ToolId.Length > 0 && item.Tool is null)
                continue;

            var node = new SlotItem { Id = id };
            if (item.ToolId.Length > 0)
            {
                node.Name = catalog.ReadItemName(item.ToolId);
                node.Tag = item.Tool;
            }
            else
            {
                node.Folder = true;
                node.Name = item.Name ?? "";
            }

            nodes.Add(id, node);
            rows.Add(item);
        }

        rows.Sort(CompareTemplateItem);
        foreach (var item in rows)
        {
            var id = item.ToolId.Length > 0 ? item.ToolId : item.FolderId;
            if (!nodes.TryGetValue(id, out var node))
                continue;

            if (item.ParentId.Length > 0 && nodes.TryGetValue(item.ParentId, out var parent))
            {
                node.Parent = parent;
                parent.Children.Add(node);
                continue;
            }

            if (item.ParentId.Length > 0)
                continue;

            tree.Items.Add(node);
        }
    }

    private static void CollectTemplateItems(IList nodes, string parentId, List<TemplateTabItemRecord> into)
    {
        var order = 0;
        foreach (var entry in nodes)
        {
            if (entry is not SlotItem node || node.IsPending || node.Id.Length == 0)
                continue;

            var row = new TemplateTabItemRecord
            {
                ParentId = parentId,
                SortOrder = order
            };
            if (node.Folder)
            {
                row.FolderId = node.Id;
                row.Name = node.Name ?? "";
            }
            else
            {
                row.ToolId = node.Id;
            }

            into.Add(row);
            order++;
            CollectTemplateItems(node.Children, node.Id, into);
        }
    }

    private static int CompareTemplateItem(TemplateTabItemRecord left, TemplateTabItemRecord right)
    {
        var parent = string.Compare(left.ParentId, right.ParentId, StringComparison.Ordinal);
        if (parent != 0)
            return parent;

        return left.SortOrder.CompareTo(right.SortOrder);
    }
}
