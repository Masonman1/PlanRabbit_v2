namespace Workbench.Editor;

public partial class MainWindow
{
    private void EditInstanceProperties(PageTreeNode node)
    {
        if (node.Kind != PageTreeKind.Instance)
            return;

        EditInstanceProperties(node.InstanceId);
    }

    private void EditInstanceProperties(string instanceId)
    {
        if (instanceId.Length == 0)
            return;

        if (!PropertiesDialog.Show(this, PropertiesTarget.ExistingInstance(instanceId, Session.Folder)).Accepted)
            return;

        PaintInstanceFaces();
        RepaintInstanceSections();
        ReloadInstanceLists();
    }
}
