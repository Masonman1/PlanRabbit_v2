using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private PageWindow? _pageWindow;

    private void PageTreeRightClick(object sender, MouseButtonEventArgs e)
    {
        var item = PageTree.HitItem(e.OriginalSource as DependencyObject);
        if (item?.DataContext is not PageTreeNode node)
            return;

        if (node.Kind == PageTreeKind.Instance)
        {
            item.IsSelected = true;
            if (item.ContextMenu is not null)
                SlotTreeView.OpenRowMenu(item.ContextMenu);

            e.Handled = true;
            return;
        }

        var menu = new ContextMenu { PlacementTarget = item };
        if (node.Kind == PageTreeKind.Folder)
        {
            item.IsSelected = true;
            var add = new MenuItem { Header = "New Folder" };
            add.Click += (_, _) => BeginNewFolder(node);
            var rename = new MenuItem { Header = "Rename" };
            rename.Click += (_, _) => PageTree.BeginRename(node);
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

        SlotTreeView.OpenRowMenu(menu);
        e.Handled = true;
    }

    private void OpenPageInWindow(PageTreeNode node)
    {
        if (node.Kind == PageTreeKind.Folder || node.IsPending || string.IsNullOrEmpty(node.Id))
            return;

        var folder = _openFolder;
        var frame = DecodeSheetFrame(folder, JobStore.JobFileFor(folder, node.FilePath));
        if (frame is null)
            return;

        PageWindow.Open(this, _pageWindow, folder, node.Id, node.Name, frame);
    }

    internal void AttachPageWindow(PageWindow window)
    {
        _pageWindow = window;
    }

    internal void DetachPageWindow(PageWindow window)
    {
        if (ReferenceEquals(_pageWindow, window))
            _pageWindow = null;
    }

    private void DeleteFolder(PageTreeNode node)
    {
        if (node.Kind != PageTreeKind.Folder)
            return;

        if (!node.IsPending && node.Id.Length > 0)
        {
            while (true)
            {
                try
                {
                    new PageGroup().DeleteFor(_openFolder, node.Id);
                    break;
                }
                catch (Exception error) when (ExternalFault.Is(error))
                {
                    if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                        continue;

                    return;
                }
                catch (Exception)
                {
                    return;
                }
            }
        }

        var parent = node.Parent;
        var children = node.Children.ToList();
        HoldPageFill();
        try
        {
            foreach (var child in children)
            {
                if (child.IsFolder)
                    PageTree.TryMove(child, parent);
                else
                    PageTree.TryMove(child, null);
            }

            RemoveFolder(node);
        }
        finally
        {
            ReleasePageFill();
        }
    }

    private void UngroupPage(PageTreeNode node)
    {
        if (node.Kind == PageTreeKind.Folder || node.IsPending || node.Id.Length == 0)
            return;

        if (node.Parent is null)
            return;

        PageTree.TryMove(node, null);
    }

    private void RemoveFolder(PageTreeNode node)
    {
        if (ReferenceEquals(PageTree.Editing, node))
            PageTree.ClearEdit();

        if (ReferenceEquals(_pageTreeAnchor, node))
            _pageTreeAnchor = null;

        if (ReferenceEquals(PageTree.PressedNode, node))
            PageTree.ClearPress();

        RemoveNode(node);
    }

    private void NewWindowClick(object sender, RoutedEventArgs e)
    {
        if (PageTree.SelectedItem is PageTreeNode node)
            OpenPageInWindow(node);
    }
}
