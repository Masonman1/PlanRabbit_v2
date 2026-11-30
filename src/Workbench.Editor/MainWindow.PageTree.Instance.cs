using System.Data.Common;
using System.IO;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private readonly Dictionary<string, string> _instanceToolNames = new(StringComparer.Ordinal);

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

    private void LoadInstanceToolNames()
    {
        _instanceToolNames.Clear();
        foreach (var tool in LinearToolList.Load())
        {
            if (tool.Id.Length == 0)
                continue;

            _instanceToolNames[tool.Id] = tool.Name.Length == 0 ? ToolTemplate.LinearName : tool.Name;
        }
    }

    private string InstanceToolName(GeometryInstance instance)
    {
        if (string.Equals(instance.ToolId, LinearToolId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(instance.ToolId, ToolTemplate.LinearDefaultId, StringComparison.OrdinalIgnoreCase))
            return ToolTemplate.LinearName;

        if (instance.ToolId.Length > 0
            && _instanceToolNames.TryGetValue(instance.ToolId, out var name)
            && name.Length > 0)
            return name;

        return ToolTemplate.LinearName;
    }

    internal void DeletePageInstance(PageTreeNode node)
    {
        if (node.Kind != PageTreeKind.Instance)
            return;

        if (!_instanceNodes.TryGetValue(node, out var info))
            return;

        if (info.InstanceId.Length == 0 || info.PageId.Length == 0)
            return;

        var folder = JobStore.FolderOf(OpenJob.HeldFolder());
        if (!JobStore.IsJobOpen(folder))
            return;

        try
        {
            var path = Path.Combine(folder, "project.sqlite");
            new GeometryStore(path).DeletePageSections(info.InstanceId, info.PageId);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return;
        }

        if (NextFinish is GeometryInstance armed
            && string.Equals(armed.Id, info.InstanceId, StringComparison.Ordinal)
            && string.Equals(info.PageId, ActiveInstancePage(), StringComparison.Ordinal))
            Sheet.ReleaseNextFinish();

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
