using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void StartInstance(PageTreeNode node)
    {
        if (!_instanceNodes.TryGetValue(node, out var info) || info.Instance is not GeometryInstance instance)
            return;

        if (instance.Id.Length == 0)
            return;

        if (ArmedOnPage(instance, info.PageId, ActiveInstancePage()))
        {
            Sheet.Stop(instance.Id);
            SyncInstanceStructure();
            return;
        }

        if (PageHasScale())
            Sheet.Arm(instance.Id, PageIdOfSheet(Sheet));

        SyncInstanceStructure();
    }

    private void ApplyInstanceMark(InstanceNodeInfo info)
    {
        if (info.Instance is not GeometryInstance instance || info.StartStop is null)
            return;

        var file = ArmedOnPage(instance, info.PageId, ActiveInstancePage())
            ? "OnOffRed16.png"
            : "OnOffGreen16.png";
        ListRowFormat.UseIcon(info.StartStop, file);
    }
}
