using System.Collections;
using System.Collections.ObjectModel;
using System.IO;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private SlotNode PageFolderNode()
    {
        return new PageTreeNode { Kind = PageTreeKind.Folder };
    }

    private void RemoveNode(PageTreeNode node)
    {
        if (node.Parent is not null)
            node.Parent.Children.Remove(node);
        else if (PageTree.ItemsSource is ObservableCollection<PageTreeNode> roots)
            roots.Remove(node);

        node.Parent = null;
    }

    private static PageTreeNode? FindPage(IEnumerable<PageTreeNode> nodes, string id)
    {
        foreach (var node in nodes)
        {
            if (node.Kind != PageTreeKind.Folder && node.Id == id)
                return node;

            if (node.Children.Count == 0)
                continue;

            var found = FindPage(node.Children, id);
            if (found is not null)
                return found;
        }

        return null;
    }

    private static string TiffPath(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return "";

        var folder = JobStore.OpenFolder;
        if (string.IsNullOrWhiteSpace(folder))
            return "";

        try
        {
            return Path.IsPathRooted(filePath)
                ? Path.GetFullPath(filePath)
                : Path.GetFullPath(Path.Combine(folder, filePath));
        }
        catch (Exception error) when (error is ArgumentException
            or NotSupportedException
            or PathTooLongException
            or IOException)
        {
            return "";
        }
    }
}

public enum PageTreeKind
{
    Page,
    Folder,
    Overlay,
    Instance
}

public sealed class PageTreeNode : SlotNode
{
    private PageTreeKind _kind = PageTreeKind.Page;

    public PageTreeKind Kind
    {
        get => _kind;
        init => _kind = value;
    }

    public string ParentId { get; set; } = "";

    public string FilePath { get; set; } = "";

    public PageTreeNode? Parent { get; set; }

    public ObservableCollection<PageTreeNode> Children { get; } = new();

    public override bool IsFolder => Kind == PageTreeKind.Folder;

    public override IList ChildItems => Children;

    public override SlotNode? ParentItem
    {
        get => Parent;
        set
        {
            Parent = value as PageTreeNode;
            ParentId = Parent?.Id ?? "";
        }
    }
}
