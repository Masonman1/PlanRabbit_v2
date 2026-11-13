using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Workbench.Editor;

public partial class SlotTreeView
{
    public event EventHandler<SlotFolderCommit>? FolderCommit;

    public Func<SlotNode>? FolderFactory { get; set; }

    public SlotNode? Editing { get; private set; }

    public void BeginFolder(SlotNode? parent)
    {
        if (Editing is not null)
            return;

        var roots = Roots();
        if (roots is null)
            return;

        if (parent is not null && (!parent.IsFolder || parent.IsPending || parent.Id.Length == 0))
            return;

        var node = FolderFactory?.Invoke() ?? new SlotItem { Folder = true };
        node.IsPending = true;
        node.IsEditing = true;
        node.EditText = "";
        node.ParentItem = parent;
        if (parent is not null)
        {
            ExpandNode?.Invoke(this, new SlotNodeArgs(parent));
            var parentItem = ContainerOf(parent);
            if (parentItem is not null)
            {
                parentItem.IsExpanded = true;
                parentItem.UpdateLayout();
            }
        }

        var siblings = parent is null ? roots : parent.ChildItems;
        siblings.Insert(FolderIndex(siblings), node);
        Editing = node;
        UpdateLayout();
        ArmEditor(node);
    }

    public void BeginRename(SlotNode node)
    {
        if (!node.IsFolder)
            return;

        if (Editing is not null && !ReferenceEquals(Editing, node))
            return;

        if (!node.IsPending)
            node.EditText = node.Name;

        node.IsEditing = true;
        Editing = node;
        UpdateLayout();
        ArmEditor(node);
    }

    public void ClearEdit()
    {
        Editing = null;
    }

    private void EditVisible(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBox box || !box.IsVisible)
            return;

        box.Focus();
        box.SelectAll();
    }

    private void EditKey(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box || box.DataContext is not SlotNode node)
            return;

        if (e.Key != Key.Enter && e.Key != Key.Escape)
            return;

        e.Handled = true;
        node.EditText = box.Text ?? "";
        if (e.Key == Key.Escape)
            CancelEdit(node);
        else
            CommitEdit(node);
    }

    private void CommitEdit(SlotNode node)
    {
        if (!node.IsFolder || !node.IsEditing)
            return;

        var name = (node.EditText ?? "").Trim();
        if (name.Length == 0)
            return;

        var args = new SlotFolderCommit(node, name);
        FolderCommit?.Invoke(this, args);
        if (args.Cancel)
            return;

        if (args.Id.Length > 0)
            node.Id = args.Id;
        else if (node.Id.Length == 0)
            node.Id = Guid.NewGuid().ToString("N");

        node.IsPending = false;
        node.Name = name;
        node.IsEditing = false;
        if (ReferenceEquals(Editing, node))
            Editing = null;
    }

    private void CancelEdit(SlotNode node)
    {
        if (node.IsPending)
            Remove(node);
        else
        {
            node.EditText = node.Name;
            node.IsEditing = false;
        }

        if (ReferenceEquals(Editing, node))
            Editing = null;
    }

    private void ArmEditor(SlotNode node)
    {
        FocusEditor(node);
        Dispatcher.BeginInvoke(new Action(() => FocusEditor(node)), DispatcherPriority.Loaded);
    }

    private void FocusEditor(SlotNode node)
    {
        ExpandNode?.Invoke(this, new SlotNodeArgs(node));
        UpdateLayout();
        var item = ContainerOf(node);
        if (item is null)
            return;

        item.IsSelected = true;
        item.BringIntoView();
        var box = EditorBox(item);
        if (box is null || !box.IsVisible)
            return;

        box.Focus();
        box.SelectAll();
    }

    private static TextBox? EditorBox(DependencyObject parent)
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is TreeViewItem)
                continue;

            if (child is TextBox box)
                return box;

            var nested = EditorBox(child);
            if (nested is not null)
                return nested;
        }

        return null;
    }
}
