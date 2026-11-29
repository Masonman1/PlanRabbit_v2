using System.Globalization;
using System.Text;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public sealed class PropertyRecord
{
    public string Group { get; set; } = "";

    public string AdvancedGroup { get; set; } = "";

    public string InputUnits { get; set; } = "";

    public string Label { get; set; } = "";

    public string ValueType { get; set; } = "";

    public string Formula { get; set; } = "";

    public int Input { get; set; }

    public string InputCondition { get; set; } = "";

    public string Units { get; set; } = "";

    public int OrderIndex { get; set; }

    public string FormPlacement { get; set; } = "";

    public bool Locked { get; set; }
}

public partial class AppCatalog
{
    private static readonly string[] LinearGroups = { "_Item", "_Takeoff Item", "_Line", "_Linear" };

    private static readonly string[] AreaGroups = { "_Item", "_Takeoff Item", "_Area" };

    private static readonly string[] CountGroups = { "_Item", "_Takeoff Item", "_Count" };

    private static readonly string[] SegmentGroups = { "_Item", "_Takeoff Item", "_Line", "_Segment" };

    private static readonly string[] AssemblyGroups = { "_Item", "_Assembly" };

    private static readonly string[] PartGroups = { "_Item", "_Part" };

    private static readonly string[] JobGroups = { "_Job" };

    private static readonly string[] ItemGroups = { "_Item" };

    public static IReadOnlyList<string> KnownGroups { get; } = CollectKnownGroups();

    public static string CanonicalType(string? type)
    {
        if (string.IsNullOrWhiteSpace(type))
            return "";

        var name = type.Trim();
        if (string.Equals(name, "Linear", StringComparison.OrdinalIgnoreCase))
            return "Linear";

        if (string.Equals(name, "Area", StringComparison.OrdinalIgnoreCase))
            return "Area";

        if (string.Equals(name, "Count", StringComparison.OrdinalIgnoreCase))
            return "Count";

        if (string.Equals(name, "Segment", StringComparison.OrdinalIgnoreCase))
            return "Segment";

        if (string.Equals(name, "Assembly", StringComparison.OrdinalIgnoreCase))
            return "Assembly";

        if (string.Equals(name, "Part", StringComparison.OrdinalIgnoreCase))
            return "Part";

        if (string.Equals(name, "Job", StringComparison.OrdinalIgnoreCase))
            return "Job";

        if (string.Equals(name, "Item", StringComparison.OrdinalIgnoreCase))
            return "Item";

        return "";
    }

    public static IReadOnlyList<string> GroupsForType(string? type)
    {
        switch (CanonicalType(type))
        {
            case "Linear":
                return LinearGroups;
            case "Area":
                return AreaGroups;
            case "Count":
                return CountGroups;
            case "Segment":
                return SegmentGroups;
            case "Assembly":
                return AssemblyGroups;
            case "Part":
                return PartGroups;
            case "Job":
                return JobGroups;
            case "Item":
                return ItemGroups;
            default:
                return Array.Empty<string>();
        }
    }

    private static void EnsureProperty(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS DefaultProperty (
                "Group" TEXT NOT NULL,
                Label TEXT NOT NULL,
                ValueType TEXT NOT NULL,
                Unit TEXT NOT NULL,
                Formula TEXT NOT NULL,
                Input INTEGER NOT NULL,
                InputCondition TEXT NOT NULL,
                Units TEXT NOT NULL,
                OrderIndex INTEGER NOT NULL,
                FormPlacement TEXT NOT NULL,
                Locked INTEGER NOT NULL,
                AdvancedGroup TEXT NOT NULL DEFAULT '',
                InputUnits TEXT NOT NULL DEFAULT '',
                PRIMARY KEY ("Group", Label)
            )
            """);
        JobSqlite.RequireColumns(
            connection,
            null,
            "DefaultProperty",
            "Group",
            "Label",
            "ValueType",
            "Unit",
            "Formula",
            "Input",
            "InputCondition",
            "Units",
            "OrderIndex",
            "FormPlacement",
            "Locked",
            "AdvancedGroup",
            "InputUnits");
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

        EnsureToolBag(connection);
    }

    public IReadOnlyList<PropertyRecord> ReadDefaultProperties()
    {
        using var connection = Open();
        return ReadStored(connection);
    }

    public IReadOnlyList<PropertyRecord> ReadTypeProperties(string? type)
    {
        using var connection = Open();
        return QueryProperties(connection, GroupsForType(type));
    }

    public string ReadToolName(string toolId)
    {
        if (string.IsNullOrEmpty(toolId))
            return "";

        using var connection = Open();
        return connection.ExecuteScalar<string>(
            """
            SELECT Name
            FROM ToolTemplate
            WHERE Id = @Id
            """,
            new { Id = toolId }) ?? "";
    }

    public int WriteToolName(string toolId, string name)
    {
        if (string.IsNullOrEmpty(toolId))
            return 0;

        var trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0)
            return 0;

        using var connection = Open();
        return connection.Execute(
            """
            UPDATE ToolTemplate
            SET Name = @Name
            WHERE Id = @Id
            """,
            new { Name = trimmed, Id = toolId });
    }

    public PropertyRecord? ReadDefaultProperty(string group, string label)
    {
        using var connection = Open();
        var row = connection.QuerySingleOrDefault<PropertyStored>(
            """
            SELECT "Group",
                   AdvancedGroup,
                   Label,
                   ValueType,
                   Formula,
                   Input,
                   InputCondition,
                   Units,
                   OrderIndex,
                   FormPlacement,
                   Locked,
                   InputUnits
            FROM DefaultProperty
            WHERE "Group" = @Group AND Label = @Label
            """,
            new { Group = group ?? "", Label = label ?? "" });
        return row is null ? null : MapProperty(row);
    }

    public int WriteDefaultProperty(PropertyRecord row, string column, string? previous = null)
    {
        if (row is null)
            throw new ArgumentNullException(nameof(row));

        using var connection = Open();
        switch (column)
        {
            case "Label":
                var label = (row.Label ?? "").Trim();
                var labelKey = previous ?? label;
                if (label.Length == 0 || (row.Group ?? "").Length == 0 || labelKey.Length == 0)
                    return 0;

                return connection.Execute(
                    """
                    UPDATE DefaultProperty
                    SET Label = @Label
                    WHERE "Group" = @Group AND Label = @Key
                    """,
                    new
                    {
                        Label = label,
                        Group = row.Group ?? "",
                        Key = labelKey
                    });
            case "Group":
                var group = row.Group ?? "";
                var groupKey = previous ?? group;
                if (!IsKnownGroup(group) || (row.Label ?? "").Length == 0 || groupKey.Length == 0)
                    return 0;

                return connection.Execute(
                    """
                    UPDATE DefaultProperty
                    SET "Group" = @Group
                    WHERE "Group" = @Key AND Label = @Label
                    """,
                    new
                    {
                        Group = group,
                        Key = groupKey,
                        Label = row.Label ?? ""
                    });
            case "InputUnits":
                return connection.Execute(
                    """
                    UPDATE DefaultProperty
                    SET InputUnits = @InputUnits
                    WHERE "Group" = @Group AND Label = @Label
                    """,
                    new
                    {
                        InputUnits = row.InputUnits ?? "",
                        Group = row.Group ?? "",
                        Label = row.Label ?? ""
                    });
            case "ValueType":
                return connection.Execute(
                    """
                    UPDATE DefaultProperty
                    SET ValueType = @ValueType
                    WHERE "Group"=@Group AND Label=@Label
                    """,
                    row);
            case "Formula":
                return connection.Execute(
                    """
                    UPDATE DefaultProperty
                    SET Formula = @Formula
                    WHERE "Group"=@Group AND Label=@Label
                    """,
                    row);
            case "Input":
                return connection.Execute(
                    """
                    UPDATE DefaultProperty
                    SET Input = @Input
                    WHERE "Group"=@Group AND Label=@Label
                    """,
                    row);
            case "Units":
                return connection.Execute(
                    """
                    UPDATE DefaultProperty
                    SET Units = @Units
                    WHERE "Group"=@Group AND Label=@Label
                    """,
                    row);
            case "OrderIndex":
                return SetDefaultOrder(connection, null, row);
            case "Locked":
                return connection.Execute(
                    """
                    UPDATE DefaultProperty
                    SET Locked = @Locked
                    WHERE "Group"=@Group AND Label=@Label
                    """,
                    new
                    {
                        row.Group,
                        row.Label,
                        Locked = row.Locked ? 1 : 0
                    });
            case "AdvancedGroup":
                return connection.Execute(
                    """
                    UPDATE DefaultProperty
                    SET AdvancedGroup = @AdvancedGroup
                    WHERE "Group"=@Group AND Label=@Label
                    """,
                    row);
            default:
                return 0;
        }
    }

    public int WriteDefaultOrder(IReadOnlyList<PropertyRecord> rows)
    {
        if (rows is null || rows.Count == 0)
            return 0;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var written = 0;
        foreach (var row in rows)
        {
            if (row is null || string.IsNullOrEmpty(row.Group) || string.IsNullOrEmpty(row.Label))
            {
                transaction.Rollback();
                return 0;
            }

            var count = SetDefaultOrder(connection, transaction, row);
            if (count == 0)
            {
                transaction.Rollback();
                return 0;
            }

            written += count;
        }

        transaction.Commit();
        return written;
    }

    private static int SetDefaultOrder(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        PropertyRecord row)
    {
        return connection.Execute(
            """
            UPDATE DefaultProperty
            SET OrderIndex = @OrderIndex
            WHERE "Group"=@Group AND Label=@Label
            """,
            row,
            transaction);
    }

    private static List<PropertyRecord> ReadStored(SqliteConnection connection)
    {
        return QueryProperties(connection, null);
    }

    private static List<PropertyRecord> QueryProperties(
        SqliteConnection connection,
        IReadOnlyList<string>? groups)
    {
        if (groups is not null && groups.Count == 0)
            return new List<PropertyRecord>();

        var filter = groups is null ? "" : """ WHERE "Group" IN @Groups""";
        var sql = """
            SELECT "Group",
                   AdvancedGroup,
                   Label,
                   ValueType,
                   Formula,
                   Input,
                   InputCondition,
                   Units,
                   OrderIndex,
                   FormPlacement,
                   Locked,
                   InputUnits
            FROM DefaultProperty
            """ + filter + """
            
            ORDER BY CASE "Group"
                WHEN '_Item' THEN 0
                WHEN '_Takeoff Item' THEN 1
                WHEN '_Line' THEN 2
                WHEN '_Linear' THEN 3
                WHEN '_Area' THEN 4
                WHEN '_Count' THEN 5
                WHEN '_Assembly' THEN 6
                WHEN '_Part' THEN 7
                WHEN '_Job' THEN 8
                ELSE 9 END,
                OrderIndex,
                Label
            """;
        var rows = groups is null
            ? connection.Query<PropertyStored>(sql)
            : connection.Query<PropertyStored>(sql, new { Groups = groups });
        var records = new List<PropertyRecord>();
        foreach (var row in rows)
            records.Add(MapProperty(row));

        return records;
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
                    InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits)
                VALUES (
                    @Group, @Label, @ValueType, '', @Formula, @Input,
                    '', @Units, @OrderIndex, '', @Locked, @AdvancedGroup, '')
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
                    AdvancedGroup = row.AdvancedGroup ?? ""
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

    private static PropertyRecord MapProperty(PropertyStored row)
    {
        return new PropertyRecord
        {
            Group = row.Group ?? "",
            AdvancedGroup = row.AdvancedGroup ?? "",
            InputUnits = row.InputUnits ?? "",
            Label = row.Label ?? "",
            ValueType = row.ValueType ?? "",
            Formula = row.Formula ?? "",
            Input = ToPropertyInt(row.Input),
            InputCondition = row.InputCondition ?? "",
            Units = row.Units ?? "",
            OrderIndex = ToPropertyInt(row.OrderIndex),
            FormPlacement = row.FormPlacement ?? "",
            Locked = row.Locked != 0
        };
    }

    private static int ToPropertyInt(long value)
    {
        if (value > int.MaxValue)
            return int.MaxValue;

        if (value < int.MinValue)
            return int.MinValue;

        return (int)value;
    }

    private sealed class PropertyStored
    {
        public string? Group { get; set; }

        public string? AdvancedGroup { get; set; }

        public string? InputUnits { get; set; }

        public string? Label { get; set; }

        public string? ValueType { get; set; }

        public string? Formula { get; set; }

        public long Input { get; set; }

        public string? InputCondition { get; set; }

        public string? Units { get; set; }

        public long OrderIndex { get; set; }

        public string? FormPlacement { get; set; }

        public long Locked { get; set; }
    }

    private static string[] CollectKnownGroups()
    {
        var groups = new List<string>();
        foreach (var set in new[]
        {
            LinearGroups,
            AreaGroups,
            CountGroups,
            SegmentGroups,
            AssemblyGroups,
            PartGroups,
            JobGroups,
            ItemGroups
        })
        {
            foreach (var name in set)
            {
                var known = false;
                foreach (var have in groups)
                {
                    if (string.Equals(have, name, StringComparison.Ordinal))
                    {
                        known = true;
                        break;
                    }
                }

                if (!known)
                    groups.Add(name);
            }
        }

        return groups.ToArray();
    }

    private static bool IsKnownGroup(string group)
    {
        foreach (var name in KnownGroups)
        {
            if (string.Equals(name, group, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool ColumnPresent(SqliteConnection connection, string table, string column)
    {
        var present = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pragma_table_info('" + table + "') WHERE name = '" + column + "'");
        return present != 0;
    }

}
