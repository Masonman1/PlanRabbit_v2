using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    public double PageListLength(GeometryInstance instance, IReadOnlyList<GeometrySection> sections)
    {
        var sum = 0.0;
        var pageId = "";
        foreach (var section in sections)
        {
            if (!instance.Sections.Contains(section))
                continue;

            if (pageId.Length == 0 && !string.IsNullOrEmpty(section.PageId))
                pageId = section.PageId;

            sum += section.Length;
        }

        if (pageId.Length == 0)
            pageId = LastPage.ShownPage(ShownTabPageId());

        sum += Sheet.OpenDraftLength(instance, pageId);
        return sum;
    }
}
