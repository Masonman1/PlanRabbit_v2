using System.Globalization;
using System.IO;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private IReadOnlyList<LegendRow> CurrentLegendRows(string pageId)
    {
        if (_legendRowsToken == _legendRowToken && _legendRowsPage == pageId)
            return _legendRows;

        _legendRowsToken = _legendRowToken;
        _legendRowsPage = pageId;
        _legendRows = LegendRows(pageId);
        return _legendRows;
    }

    private int LegendMark()
    {
        var origin = ToView(0, 0);
        var axis = ToView(1, 0);
        var pageId = ScalePageId();
        var hash = new HashCode();
        hash.Add(pageId);
        hash.Add(_frameWidth);
        hash.Add(_frameHeight);
        hash.Add(origin.X);
        hash.Add(origin.Y);
        hash.Add(axis.X);
        hash.Add(axis.Y);
        hash.Add(_legendFont);
        hash.Add(_legendRowToken);
        if (_legendBox.TryGetValue(pageId, out var box))
        {
            hash.Add(box.X);
            hash.Add(box.Y);
            hash.Add(box.Width);
            hash.Add(box.Height);
        }

        return hash.ToHashCode();
    }

    private IReadOnlyList<GeometryInstance>? LoadLegendInstances()
    {
        var store = JobGeometryStore(_folder);
        if (store is null)
            return null;

        try
        {
            return store.LoadJob();
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or System.Data.Common.DbException
            or NullReferenceException)
        {
            return null;
        }
    }

    private static bool SectionOnPage(GeometrySection section, string pageId)
    {
        if (string.IsNullOrEmpty(pageId) || string.IsNullOrEmpty(section.PageId))
            return true;

        return section.PageId == pageId;
    }

    private static bool IsLinear(GeometryInstance instance)
    {
        return IsLinearToken(instance.Type) || IsLinearToken(instance.ToolId);
    }

    private static bool IsLinearToken(string? value)
    {
        return string.Equals(value, "linear", StringComparison.OrdinalIgnoreCase);
    }

    private static string RowName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Linear";

        return name.Trim();
    }

    private static string FormatLegend(IReadOnlyList<LegendRow> rows)
    {
        if (rows.Count == 0)
            return "";

        var lines = new string[rows.Count];
        for (var i = 0; i < rows.Count; i++)
        {
            var name = string.IsNullOrWhiteSpace(rows[i].Name) ? "Linear" : rows[i].Name.Trim();
            var length = rows[i].Feet.ToString("0.##", CultureInfo.InvariantCulture);
            lines[i] = name + "  " + length;
        }

        return string.Join('\n', lines);
    }
}
