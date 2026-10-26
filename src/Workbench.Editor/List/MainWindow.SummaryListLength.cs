using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    public double SummaryListLength(GeometryInstance instance)
    {
        if (instance.Sections.Count == 0)
            return 0;

        var sum = 0.0;
        foreach (var section in instance.Sections)
            sum += section.Length;

        return sum;
    }
}
