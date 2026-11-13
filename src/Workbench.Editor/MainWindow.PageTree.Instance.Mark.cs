using System.Windows.Controls;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void OnInstanceStartStopClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        if (sender is not Image mark || mark.Tag is not PageTreeNode node)
            return;

        if (!_instanceNodes.TryGetValue(node, out var info) || info.Instance is not GeometryInstance instance)
            return;

        if (instance.Id.Length == 0)
            return;

        e.Handled = true;
        if (ArmedOnPage(instance, info.PageId, ActiveInstancePage()))
        {
            Sheet.Stop();
            SyncInstanceStructure();
            return;
        }

        if (PageHasScale())
            Sheet.Arm(instance);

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
