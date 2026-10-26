using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    public IReadOnlyList<GeometryInstance> SummaryList(IReadOnlyList<GeometryInstance> instances)
    {
        var listed = new List<GeometryInstance>();
        foreach (var instance in instances)
        {
            if (instance.Sections.Count == 0)
                continue;

            listed.Add(instance);
        }

        return listed;
    }
}
