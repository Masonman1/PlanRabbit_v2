using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private PageTreeNode? _pageTreeEdit;

    private void NewFolderClick(object sender, RoutedEventArgs e)
    {
        PageTreeNode? parent = null;
        if (PageTree.SelectedItem is PageTreeNode selected
            && selected.Kind == PageTreeKind.Folder
            && !selected.IsPending)
        {
            parent = selected;
        }

        BeginNewFolder(parent);
    }

    private void PageTreeEditVisible(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBox box || !box.IsVisible)
            return;

        box.Focus();
        box.SelectAll();
    }

    private void PageTreeEditKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box || box.DataContext is not PageTreeNode node)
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

    private void BeginNewFolder(PageTreeNode? parent)
    {
        if (_pageTreeEdit is not null || !JobStore.IsOpen)
            return;

        if (PageTree.ItemsSource is not ObservableCollection<PageTreeNode> roots)
            return;

        if (parent is not null && (parent.Kind != PageTreeKind.Folder || parent.IsPending || parent.Id.Length == 0))
            return;

        var node = new PageTreeNode
        {
            Kind = PageTreeKind.Folder,
            IsPending = true,
            Parent = parent,
            ParentId = parent?.Id ?? "",
            IsEditing = true,
            EditText = ""
        };
        if (parent is not null)
        {
            Reveal(parent);
            var parentItem = ContainerOf(PageTree, parent);
            if (parentItem is not null)
            {
                parentItem.IsExpanded = true;
                parentItem.UpdateLayout();
            }
        }

        var siblings = parent?.Children ?? roots;
        siblings.Insert(FolderInsertIndex(siblings), node);
        _pageTreeEdit = node;
        PageTree.UpdateLayout();
        ArmEditor(node);
    }

    private void BeginRename(PageTreeNode node)
    {
        if (node.Kind != PageTreeKind.Folder)
            return;

        if (_pageTreeEdit is not null && !ReferenceEquals(_pageTreeEdit, node))
            return;

        if (!node.IsPending)
            node.EditText = node.Name;

        node.IsEditing = true;
        _pageTreeEdit = node;
        PageTree.UpdateLayout();
        ArmEditor(node);
    }

    private void CommitEdit(PageTreeNode node)
    {
        if (node.Kind != PageTreeKind.Folder || !node.IsEditing)
            return;

        var name = (node.EditText ?? "").Trim();
        if (name.Length == 0)
            return;

        try
        {
            if (node.IsPending)
            {
                node.Id = new PageGroup().Add(name, node.ParentId);
                node.IsPending = false;
            }
            else
            {
                new PageGroup().Save(node.Id, name, node.ParentId);
            }
        }
        catch (Exception)
        {
            return;
        }

        node.Name = name;
        node.IsEditing = false;
        if (ReferenceEquals(_pageTreeEdit, node))
            _pageTreeEdit = null;
    }

    private void CancelEdit(PageTreeNode node)
    {
        if (node.IsPending)
            RemoveNode(node);
        else
        {
            node.EditText = node.Name;
            node.IsEditing = false;
        }

        if (ReferenceEquals(_pageTreeEdit, node))
            _pageTreeEdit = null;
    }

    private void ArmEditor(PageTreeNode node)
    {
        FocusEditor(node);
        Dispatcher.BeginInvoke(new Action(() => FocusEditor(node)), DispatcherPriority.Loaded);
    }

    private void FocusEditor(PageTreeNode node)
    {
        Reveal(node);
        var item = ContainerOf(PageTree, node);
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
