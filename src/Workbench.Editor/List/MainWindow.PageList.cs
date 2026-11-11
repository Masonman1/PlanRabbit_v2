using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    public IReadOnlyList<GeometryInstance> PageList(IReadOnlyList<GeometryInstance> instances)
    {
        var listed = new List<GeometryInstance>();
        foreach (var instance in instances)
        {
            if (instance.Id.Length == 0)
                continue;

            var seen = false;
            foreach (var row in listed)
            {
                if (!string.Equals(row.Id, instance.Id, StringComparison.Ordinal))
                    continue;

                seen = true;
                break;
            }

            if (!seen)
                listed.Add(instance);
        }

        return listed;
    }
}
