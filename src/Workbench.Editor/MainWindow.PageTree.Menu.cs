using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void PageTreeRightClick(object sender, MouseButtonEventArgs e)
    {
        var item = HitFolder(e.OriginalSource as DependencyObject);
        if (item?.DataContext is not PageTreeNode node)
            return;

        var menu = new ContextMenu { PlacementTarget = item };
        if (node.Kind == PageTreeKind.Folder)
        {
            item.IsSelected = true;
            var add = new MenuItem { Header = "New Folder" };
            add.Click += (_, _) => BeginNewFolder(node);
            var rename = new MenuItem { Header = "Rename" };
            rename.Click += (_, _) => BeginRename(node);
            var delete = new MenuItem { Header = "Delete" };
            delete.Click += (_, _) => DeleteFolder(node);
            menu.Items.Add(add);
            menu.Items.Add(rename);
            menu.Items.Add(delete);
        }
        else
        {
            // Selecting the row raises SelectedItemChanged, which loads the page into the active tab.
            var open = new MenuItem { Header = "Open in new tab" };
            open.Click += (_, _) => OpenPageInNewTab(node);
            var inWindow = new MenuItem { Header = "Open in window" };
            inWindow.Click += (_, _) => OpenPageInWindow(node);
            var ungroup = new MenuItem { Header = "Ungroup" };
            ungroup.Click += (_, _) => UngroupPage(node);
            menu.Items.Add(open);
            menu.Items.Add(inWindow);
            menu.Items.Add(ungroup);
        }

        menu.IsOpen = true;
        e.Handled = true;
    }

    private void OpenPageInWindow(PageTreeNode node)
    {
        if (node.Kind == PageTreeKind.Folder || node.IsPending || string.IsNullOrEmpty(node.Id))
            return;

        var frame = DecodeSheetFrame(TiffPath(node.FilePath));
        if (frame is null)
            return;

        PageWindow.Open(node.Id, node.Name, frame);
    }

    private void DeleteFolder(PageTreeNode node)
    {
        if (node.Kind != PageTreeKind.Folder)
            return;

        if (!node.IsPending && node.Id.Length > 0)
        {
            try
            {
                new PageGroup().Delete(node.Id);
            }
            catch (Exception)
            {
                return;
            }
        }

        var parent = node.Parent;
        var children = node.Children.ToList();
        _pageTreeFilling = true;
        try
        {
            foreach (var child in children)
            {
                if (child.Kind == PageTreeKind.Folder)
                    PlaceMoved(child, parent);
                else
                    PlaceMoved(child, null);
            }

            RemoveFolder(node);
        }
        finally
        {
            _pageTreeFilling = false;
        }
    }

    private void UngroupPage(PageTreeNode node)
    {
        if (node.Kind == PageTreeKind.Folder || node.IsPending || node.Id.Length == 0)
            return;

        try
        {
            new PageGroup().ClearPage(node.Id);
        }
        catch (Exception)
        {
            return;
        }

        if (node.Parent is null)
            return;

        _pageTreeFilling = true;
        try
        {
            PlaceMoved(node, null);
        }
        finally
        {
            _pageTreeFilling = false;
        }
    }

    private void RemoveFolder(PageTreeNode node)
    {
        if (ReferenceEquals(_pageTreeEdit, node))
            _pageTreeEdit = null;

        if (ReferenceEquals(_pageTreeAnchor, node))
            _pageTreeAnchor = null;

        if (ReferenceEquals(_pageTreePressNode, node))
        {
            _pageTreePressNode = null;
            _pageTreePress = null;
        }

        RemoveNode(node);
    }
}
