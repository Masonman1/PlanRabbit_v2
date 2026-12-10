using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private int SelectionCount => CurrentSelection().SectionIds.Count;

    private bool SelectionOwns(GeometrySection section)
    {
        if (section.Id <= 0)
            return false;

        foreach (var id in CurrentSelection().SectionIds)
        {
            if (id == section.Id)
                return true;
        }

        return false;
    }

    private List<GeometrySection> SelectedSections()
    {
        var list = new List<GeometrySection>();
        foreach (var section in Sections)
        {
            if (SelectionOwns(section))
                list.Add(section);
        }

        return list;
    }

    private static GeometrySelectionFact SelectionFactFrom(IReadOnlyList<GeometrySection> sections)
    {
        var instance = "";
        var mixed = false;
        var ids = new List<long>();
        foreach (var section in sections)
        {
            if (section.Id <= 0)
                continue;

            ids.Add(section.Id);
            if (instance.Length == 0)
                instance = section.InstanceId ?? "";
            else if (!string.Equals(instance, section.InstanceId, StringComparison.Ordinal))
                mixed = true;
        }

        if (mixed)
            instance = "";

        return new GeometrySelectionFact(instance, ids);
    }

    private GeometrySelectionFact SelectionOnly(GeometrySection section)
    {
        return SelectionFactFrom(new[] { section });
    }

    private GeometrySelectionFact SelectionPlus(GeometrySection section)
    {
        var list = SelectedSections();
        if (!SelectionOwns(section))
            list.Add(section);

        return SelectionFactFrom(list);
    }

    private GeometrySelectionFact SelectionMinus(GeometrySection section)
    {
        var list = SelectedSections();
        list.RemoveAll(item => item.Id == section.Id);
        return SelectionFactFrom(list);
    }
}
