using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void PageTreeMoving(object sender, SlotMoveArgs e)
    {
        HoldPageFill();
        if (e.Node is not PageTreeNode node)
            return;

        try
        {
            var folder = JobStore.FolderOf(OpenJob.HeldFolder());
            if (node.IsFolder)
            {
                if (node.Name.Trim().Length == 0)
                {
                    e.Cancel = true;
                    return;
                }

                var parentId = e.Parent is PageTreeNode parent ? parent.Id : "";
                new PageGroup().SaveFor(folder, node.Id, node.Name, parentId);
            }
            else if (e.Parent is null)
            {
                new PageGroup().ClearPageFor(folder, node.Id);
            }
            else if (e.Parent is PageTreeNode parent)
            {
                new PageGroup().MovePageFor(folder, node.Id, parent.Id);
            }
            else
            {
                e.Cancel = true;
            }
        }
        catch (Exception)
        {
            e.Cancel = true;
        }
    }

    private void PageTreeMoved(object sender, SlotMoveArgs e)
    {
        ReleasePageFill();
    }
}
