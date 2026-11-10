using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    public double PageListLength(GeometryInstance instance, IReadOnlyList<GeometrySection> sections)
    {
        var sum = 0.0;
        foreach (var section in sections)
        {
            if (!instance.Sections.Contains(section))
                continue;

            sum += section.Length;
        }

        sum += Sheet.OpenDraftLength(instance, LastPage.ShownPage());
        return sum;
    }
}
