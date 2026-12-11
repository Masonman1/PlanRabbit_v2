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
        if (_openFolder.Length == 0)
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

        if (Session.Phase != JobSession.State.Open || !JobStore.IsComplete(_openFolder))
        {
            e.Cancel = true;
            return;
        }

        if (!node.IsPending && node.Id.Length == 0)
        {
            e.Cancel = true;
            return;
        }

        var folder = _openFolder;
        string? refused;
        if (node.IsPending)
        {
            refused = new PageGroup().AddFor(folder, e.Name, node.ParentId, out var id);
            if (refused is null)
                e.Id = id;
        }
        else
        {
            refused = new PageGroup().SaveFor(folder, node.Id, e.Name, node.ParentId);
        }

        if (refused is null)
            return;

        e.Cancel = true;
        MessageBox.Show(this, refused, "Page", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
