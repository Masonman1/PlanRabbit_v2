using System.Globalization;
using System.Text;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class AppCatalog
{
    private static void SeedDefaultProperties(SqliteConnection connection)
    {
        var count = connection.ExecuteScalar<long>("SELECT COUNT(*) FROM DefaultProperty");
        if (count == 0)
        {
            using var transaction = connection.BeginTransaction();
            if (!ReplaceDefaultRows(connection, transaction))
            {
                transaction.Rollback();
                throw new InvalidOperationException("default-properties.csv is missing.");
            }

            transaction.Commit();
        }
    }

    private static bool ReplaceDefaultRows(SqliteConnection connection, SqliteTransaction transaction)
    {
        var path = FindDefaultPropertiesCsv();
        if (path is null)
            return false;

        var rows = ReadDefaultCsv(path);
        connection.Execute("DELETE FROM DefaultProperty", transaction: transaction);
        foreach (var row in rows)
        {
            connection.Execute(
                """
                INSERT INTO DefaultProperty (
                    "Group", Label, ValueType, Unit, Formula, Input,
                    InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits,
                    OnForm, FormOrder, FormWidth, FormHeight, FormX, FormY, FormLabelGap, FormLeadingGap,
                    Type, DecimalPlaces, Hidden)
                VALUES (
                    @Group, @Label, @ValueType, '', @Formula, @Input,
                    '', @Units, @OrderIndex, '', @Locked, @AdvancedGroup, '',
                    @OnForm, @FormOrder, '', '', '', '', '', '',
                    @Type, @DecimalPlaces, @Hidden)
                """,
                new
                {
                    Group = row.Group ?? "",
                    Label = row.Label ?? "",
                    ValueType = row.ValueType ?? "",
                    Formula = row.Formula ?? "",
                    Input = row.Input,
                    Units = row.Units ?? "",
                    OrderIndex = row.OrderIndex,
                    Locked = row.Locked ? 1 : 0,
                    AdvancedGroup = row.AdvancedGroup ?? "",
                    OnForm = SeedOnForm(row.Label),
                    FormOrder = SeedFormOrder(row.Label),
                    Type = SeedType(row.Label),
                    DecimalPlaces = 0,
                    Hidden = 0
                },
                transaction);
        }

        return true;
    }

    private static string? FindDefaultPropertiesCsv()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
        {
            if (string.IsNullOrEmpty(start))
                continue;

            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                var candidate = Path.Combine(dir.FullName, "artifacts", "default-properties.csv");
                if (File.Exists(candidate))
                    return candidate;

                dir = dir.Parent;
            }
        }

        return null;
    }

    private static int SeedOnForm(string? label)
    {
        if (string.Equals(label, "Name", StringComparison.Ordinal)
            || string.Equals(label, "Color", StringComparison.Ordinal)
            || string.Equals(label, "Takeoff", StringComparison.Ordinal))
            return 1;

        return 0;
    }

    private static int SeedFormOrder(string? label)
    {
        if (string.Equals(label, "Name", StringComparison.Ordinal))
            return 0;

        if (string.Equals(label, "Color", StringComparison.Ordinal))
            return 1;

        if (string.Equals(label, "Takeoff", StringComparison.Ordinal))
            return 2;

        return 0;
    }

    private static List<PropertyRecord> ReadDefaultCsv(string path)
    {
        var table = ParseCsv(File.ReadAllText(path));
        if (table.Count == 0)
            throw new InvalidDataException("default-properties.csv has no header.");

        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        var header = table[0];
        for (var i = 0; i < header.Length; i++)
            map[header[i]] = i;

        foreach (var name in new[]
        {
            "Group",
            "Label",
            "ValueType",
            "Formula",
            "Input",
            "Units",
            "OrderIndex",
            "Locked",
            "AdvancedGroup"
        })
        {
            if (!map.ContainsKey(name))
                throw new InvalidDataException("default-properties.csv is missing " + name + ".");
        }

        var rows = new List<PropertyRecord>();
        for (var i = 1; i < table.Count; i++)
        {
            var fields = table[i];
            if (fields.Length == 0 || (fields.Length == 1 && fields[0].Length == 0))
                continue;

            var label = Field(fields, map, "Label");
            if (label.Length == 0)
                continue;

            rows.Add(new PropertyRecord
            {
                Group = Field(fields, map, "Group"),
                AdvancedGroup = Field(fields, map, "AdvancedGroup"),
                Label = label,
                ValueType = Field(fields, map, "ValueType"),
                Formula = Field(fields, map, "Formula"),
                Input = ReadCsvInt(Field(fields, map, "Input")),
                Units = Field(fields, map, "Units"),
                OrderIndex = ReadCsvInt(Field(fields, map, "OrderIndex")),
                Locked = Field(fields, map, "Locked") == "1"
            });
        }

        return rows;
    }

    private static string Field(string[] fields, Dictionary<string, int> map, string name)
    {
        var index = map[name];
        if (index >= fields.Length)
            return "";

        return fields[index] ?? "";
    }

    private static int ReadCsvInt(string text)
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
