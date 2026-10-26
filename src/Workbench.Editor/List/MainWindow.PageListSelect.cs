using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    public List<GeometrySection> Selection { get; } = new();

    public void PageListSelect(GeometryInstance instance, IReadOnlyList<GeometrySection> sections)
    {
        Selection.Clear();
        foreach (var section in sections)
        {
            if (!instance.Sections.Contains(section))
                continue;

            Selection.Add(section);
        }
    }
}
