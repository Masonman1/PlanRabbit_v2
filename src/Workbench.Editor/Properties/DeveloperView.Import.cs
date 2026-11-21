using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public partial class DeveloperView
{
    private const string ScanFileName = "planswift-data-scan.csv";

    private void ImportLayerPropertiesClick(object sender, RoutedEventArgs e)
    {
        var path = FindScan();
        if (path is null)
        {
            Tell("planswift-data-scan.csv was not found.");
            return;
        }

        List<(string Layer, LayerPropertyRecord Row)> rows;
        try
        {
            rows = ReadScan(path);
        }
        catch (Exception error) when (error is IOException
            or UnauthorizedAccessException
            or InvalidDataException)
        {
            Tell("The scan could not be read.");
            return;
        }

        if (!Catalog(() => new AppCatalog().ImportLayerProperties(rows)))
        {
            Tell("The scan could not be imported.");
            return;
        }

        LoadLayerProperties(null);
    }

    private static string? FindScan()
    {
        foreach (var start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            if (string.IsNullOrEmpty(start))
                continue;

            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                var candidate = Path.Combine(dir.FullName, ScanFileName);
                if (File.Exists(candidate))
                    return candidate;

                dir = dir.Parent;
            }
        }

        return null;
    }

    private static List<(string Layer, LayerPropertyRecord Row)> ReadScan(string path)
    {
        var table = ParseCsv(File.ReadAllText(path));
        if (table.Count == 0)
            throw new InvalidDataException("The scan has no header.");

        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        var header = table[0];
        for (var i = 0; i < header.Length; i++)
            map[header[i]] = i;

        foreach (var name in new[]
        {
            "RelativeFolder",
            "PropertyName",
            "PropertyClass",
            "Group",
            "FormulaOrValue",
            "Input",
            "InputCondition",
            "Units",
            "OrderIndex"
        })
        {
            if (!map.ContainsKey(name))
                throw new InvalidDataException("The scan is missing " + name + ".");
        }

        var width = 0;
        foreach (var index in map.Values)
        {
            if (index >= width)
                width = index + 1;
        }

        var rows = new List<(string Layer, LayerPropertyRecord Row)>();
        for (var i = 1; i < table.Count; i++)
        {
            var fields = table[i];
            if (fields.Length < width)
                continue;

            var layer = LayerOf(fields[map["RelativeFolder"]]);
            if (layer is null)
                continue;

            rows.Add((layer, new LayerPropertyRecord
            {
                PropertyKey = fields[map["PropertyName"]],
                ValueType = fields[map["PropertyClass"]],
                Group = fields[map["Group"]],
                Formula = fields[map["FormulaOrValue"]],
                Input = ReadInput(fields[map["Input"]]),
                InputCondition = fields[map["InputCondition"]],
                Units = fields[map["Units"]],
                OrderIndex = ReadOrder(fields[map["OrderIndex"]]),
                Locked = false,
                FormPlacement = ""
            }));
        }

        return rows;
    }

    private static string? LayerOf(string path)
    {
        var folder = path ?? "";
        if (folder.Contains("_Item", StringComparison.Ordinal)
            && !folder.Contains("_Takeoff", StringComparison.Ordinal)
            && !folder.Contains("_Assembly", StringComparison.Ordinal))
            return "Base";

        if (folder.Contains("_Takeoff Section", StringComparison.Ordinal)
            && !folder.Contains("_Line", StringComparison.Ordinal)
            && !folder.Contains("_Area", StringComparison.Ordinal)
            && !folder.Contains("_Count", StringComparison.Ordinal))
            return "Takeoff";

        if (folder.Contains("_Line Section", StringComparison.Ordinal)
            || folder.Contains("_Line", StringComparison.Ordinal)
            || folder.Contains("_Linear", StringComparison.Ordinal))
            return "Linear";

        if (folder.Contains("_Area Section", StringComparison.Ordinal)
            || folder.Contains("_Area", StringComparison.Ordinal))
            return "Area";

        if (folder.Contains("_Count Section", StringComparison.Ordinal)
            || folder.Contains("_Count", StringComparison.Ordinal))
            return "Count";

        if (folder.Contains("_Assembly", StringComparison.Ordinal))
            return "Assembly";

        if (folder.Contains("_Item", StringComparison.Ordinal))
            return "Item";

        if (folder.Contains("Job", StringComparison.Ordinal))
            return "Job";

        return null;
    }

    private static int ReadInput(string text)
    {
        var source = (text ?? "").Trim();
        if (source.Length == 0)
            return 0;

        if (string.Equals(source, "True", StringComparison.OrdinalIgnoreCase))
            return 1;

        if (string.Equals(source, "False", StringComparison.OrdinalIgnoreCase))
            return 0;

        return int.TryParse(source, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number
            : 0;
    }

    private static int ReadOrder(string text)
    {
        var source = (text ?? "").Trim();
        if (source.Length == 0)
            return 0;

        return int.TryParse(source, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number
            : 0;
    }

    private static List<string[]> ParseCsv(string text)
    {
        var rows = new List<string[]>();
        var field = new StringBuilder();
        var fields = new List<string>();
        var quoted = false;
        var source = text ?? "";
        for (var i = 0; i < source.Length; i++)
        {
            var ch = source[i];
            if (quoted)
            {
                if (ch == '"')
                {
                    if (i + 1 < source.Length && source[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        quoted = false;
                    }
                }
                else
                {
                    field.Append(ch);
                }

                continue;
            }

            if (ch == '"')
            {
                quoted = true;
                continue;
            }

            if (ch == ',')
            {
                fields.Add(field.ToString());
                field.Clear();
                continue;
            }

            if (ch == '\n')
            {
                fields.Add(field.ToString());
                field.Clear();
                rows.Add(fields.ToArray());
                fields.Clear();
                continue;
            }

            if (ch == '\r')
                continue;

            field.Append(ch);
        }

        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            rows.Add(fields.ToArray());
        }

        return rows;
    }
}
