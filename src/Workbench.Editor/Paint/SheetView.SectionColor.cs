using System.Data.Common;
using System.IO;
using System.Windows.Media;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private readonly struct SectionColorMap
    {
        private readonly Dictionary<GeometrySection, Brush> _brush;
        private readonly HashSet<GeometrySection> _hidden;

        public SectionColorMap(Dictionary<GeometrySection, Brush> brush, HashSet<GeometrySection> hidden)
        {
            _brush = brush;
            _hidden = hidden;
        }

        public bool Hidden(GeometrySection section)
        {
            return _hidden.Contains(section);
        }

        public Brush? Color(GeometrySection section)
        {
            return _brush.TryGetValue(section, out var brush) ? brush : null;
        }
    }

    private SectionColorMap ReadSectionColor()
    {
        var brushes = new Dictionary<GeometrySection, Brush>();
        var hidden = new HashSet<GeometrySection>();
        var store = JobGeometryStore(_folder);
        if (store is null)
            return new SectionColorMap(brushes, hidden);

        IReadOnlyList<GeometryInstance> instances;
        IReadOnlyList<(string InstanceId, string PageId, bool Visible)> pages;
        try
        {
            instances = store.LoadJob();
            pages = store.ReadPageVisible();
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return new SectionColorMap(brushes, hidden);
        }

        var pageVisible = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var row in pages)
            pageVisible[row.InstanceId + "\n" + row.PageId] = row.Visible;

        var colors = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var section in Sections)
        {
            GeometryInstance? owner = null;
            foreach (var instance in instances)
            {
                foreach (var stored in instance.Sections)
                {
                    if (!SameStoredSection(stored, section))
                        continue;

                    owner = instance;
                    break;
                }

                if (owner is not null)
                    break;
            }

            if (owner is null)
                continue;

            if (pageVisible.TryGetValue(owner.Id + "\n" + section.PageId, out var visible) && !visible)
                hidden.Add(section);

            if (!colors.TryGetValue(owner.Id, out var color))
            {
                color = store.ReadBagValue(owner.Id, AppCatalog.ScaffoldColor);
                colors[owner.Id] = color;
            }

            if (string.IsNullOrWhiteSpace(color))
                continue;

            brushes[section] = ListRowFormat.Swatch(color);
        }

        return new SectionColorMap(brushes, hidden);
    }
}
