using System.Data.Common;
using System.IO;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private const string LinearToolId = "Linear";

    public string ArmedToolId { get; set; } = "";

    public GeometryDraft Draft { get; private set; } = new();

    public void ToolArm()
    {
        if (!PageHasScale())
            return;

        ArmedToolId = LinearToolId;
        Draft = new GeometryDraft();
    }

    private bool PageHasScale()
    {
        var pageId = Sheet.ScalePageId();
        if (string.IsNullOrEmpty(pageId))
            return false;

        try
        {
            return new PageStore().TryScale(pageId, out _, out _);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return false;
        }
    }
}
