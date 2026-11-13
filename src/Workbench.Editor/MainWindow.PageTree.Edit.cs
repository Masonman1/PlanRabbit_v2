using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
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

    private void BeginNewFolder(PageTreeNode? parent)
    {
        if (!JobStore.IsOpen)
            return;

        PageTree.BeginFolder(parent);
    }

    private void PageFolderCommit(object sender, SlotFolderCommit e)
    {
        if (e.Node is not PageTreeNode node || !node.IsFolder)
        {
            e.Cancel = true;
            return;
        }

        try
        {
            if (node.IsPending)
                e.Id = new PageGroup().Add(e.Name, node.ParentId);
            else
                new PageGroup().Save(node.Id, e.Name, node.ParentId);
        }
        catch (Exception)
        {
            e.Cancel = true;
        }
    }
}
