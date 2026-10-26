using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    public IReadOnlyList<GeometryInstance> PageList(IReadOnlyList<GeometrySection> sections, IReadOnlyList<GeometryInstance> instances)
    {
        var listed = new List<GeometryInstance>();
        if (sections.Count == 0)
            return listed;

        foreach (var instance in instances)
        {
            if (listed.Contains(instance))
                continue;

            foreach (var owned in instance.Sections)
            {
                if (!sections.Contains(owned))
                    continue;

                listed.Add(instance);
                break;
            }
        }

        return listed;
    }
}
