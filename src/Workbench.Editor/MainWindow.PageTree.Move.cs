using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void PageTreeMoving(object sender, SlotMoveArgs e)
    {
        HoldPageFill();
        if (e.Node is not PageTreeNode node)
            return;

        if (Session.Phase != JobSession.State.Open || !JobStore.IsComplete(_openFolder) || node.Id.Length == 0)
        {
            e.Cancel = true;
            return;
        }

        var folder = _openFolder;
        string? missing = null;
        if (node.IsFolder)
        {
            if (node.Name.Trim().Length == 0)
            {
                e.Cancel = true;
                return;
            }

            var parentId = e.Parent is PageTreeNode parent ? parent.Id : "";
            missing = new PageGroup().SaveFor(folder, node.Id, node.Name, parentId);
        }
        else if (e.Parent is null)
        {
            missing = new PageGroup().ClearPageFor(folder, node.Id);
        }
        else if (e.Parent is PageTreeNode pageParent)
        {
            missing = new PageGroup().MovePageFor(folder, node.Id, pageParent.Id);
        }
        else
        {
            e.Cancel = true;
        }

        if (missing is null)
            return;

        e.Cancel = true;
        MessageBox.Show(this, missing, "Page", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void PageTreeMoved(object sender, SlotMoveArgs e)
    {
        ReleasePageFill();
    }
}
