using System.Data.Common;
using System.IO;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private string ActiveInstancePage()
    {
        var shown = LastPage.ShownPage(ShownTabPageId());
        if (!string.IsNullOrEmpty(shown))
            return shown;

        return Sheet.ScalePageId();
    }

    private bool ArmedOnPage(GeometryInstance instance, string pageId, string active)
    {
        if (active.Length == 0 || instance.Id.Length == 0)
            return false;

        if (!string.Equals(pageId, active, StringComparison.Ordinal))
            return false;

        return Sheet.StopCircle(instance.Id);
    }

    private static bool OnInstancePage(GeometryInstance instance, string pageId)
    {
        if (pageId.Length == 0)
            return false;

        foreach (var section in instance.Sections)
        {
            if (string.Equals(section.PageId, pageId, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    internal void DeletePageInstance(PageTreeNode node)
    {
        if (node.Kind != PageTreeKind.Instance)
            return;

        if (!_instanceNodes.TryGetValue(node, out var info))
            return;

        if (info.InstanceId.Length == 0 || info.PageId.Length == 0)
            return;

        var folder = _openFolder;
        if (folder.Length == 0)
            return;

        while (true)
        {
            try
            {
                var path = Path.Combine(folder, "project.sqlite");
                new GeometryStore(path).DeletePageSections(info.InstanceId, info.PageId);
                break;
            }
            catch (Exception error) when ((error is InvalidOperationException
                or IOException
                or ArgumentException
                or DbException) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error) when (error is InvalidOperationException
                or IOException
                or ArgumentException
                or DbException)
            {
                return;
            }
        }

        if (string.Equals(info.PageId, ActiveInstancePage(), StringComparison.Ordinal))
            Sheet.ReleaseRecord(info.InstanceId);

        ApplyStoredInstances(info.PageId);
    }

    private sealed class InstanceNodeInfo
    {
        public string InstanceId { get; init; } = "";

        public string PageId { get; init; } = "";

        public GeometryInstance? Instance { get; set; }

        public bool Visible { get; set; } = true;

        public Image? StartStop { get; set; }

        public TextBlock? Total { get; set; }

        public Button? Swatch { get; set; }

        public ToggleButton? VisibleToggle { get; set; }

        public string? ShownColor { get; set; }
    }
}
