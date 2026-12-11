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
        if (!JobOpen())
            return null;

        var store = JobGeometryStore(_folder);
        if (store is null)
            return null;

        while (true)
        {
            try
            {
                return store.LoadJob();
            }
            catch (Exception error) when ((error is IOException or System.Data.Common.DbException) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(HostWindow(), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return null;
            }
            catch (Exception error) when (error is IOException or System.Data.Common.DbException)
            {
                return null;
            }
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
        return (name ?? "").Trim();
    }

    private static string FormatLegend(IReadOnlyList<LegendRow> rows)
    {
        if (rows.Count == 0)
            return "";

        var lines = new string[rows.Count];
        for (var i = 0; i < rows.Count; i++)
        {
            var name = rows[i].Name ?? "";
            var length = rows[i].Feet.ToString("0.##", CultureInfo.InvariantCulture);
            lines[i] = name + "  " + length;
        }

        return string.Join('\n', lines);
    }
}
