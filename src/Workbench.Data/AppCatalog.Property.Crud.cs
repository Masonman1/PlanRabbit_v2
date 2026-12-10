using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public sealed class PropertyRecord
{
    public string Group { get; set; } = "";

    public string AdvancedGroup { get; set; } = "";

    public string InputUnits { get; set; } = "";

    public string Name { get; set; } = "";

    public string ValueType { get; set; } = "";

    public string Formula { get; set; } = "";

    public int Input { get; set; }

    public string InputCondition { get; set; } = "";

    public string Units { get; set; } = "";

    public int OrderIndex { get; set; }

    public string FormPlacement { get; set; } = "";

    public int OnForm { get; set; }

    public int FormOrder { get; set; }

    public string FormWidth { get; set; } = "";

    public string FormHeight { get; set; } = "";

    public string FormX { get; set; } = "";

    public string FormY { get; set; } = "";

    public string FormLabelGap { get; set; } = "";

    public string FormLeadingGap { get; set; } = "";

    public string Type { get; set; } = "";

    public int DecimalPlaces { get; set; }

    public int Hidden { get; set; }

    public bool Locked { get; set; }

    internal static int Clamp(long value)
    {
        if (value > int.MaxValue)
            return int.MaxValue;

        if (value < int.MinValue)
            return int.MinValue;

        return (int)value;
    }
}

public partial class AppCatalog
{
    private static void EnsureProperty(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS DefaultProperty (
                "Group" TEXT NOT NULL,
                Name TEXT NOT NULL,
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
                OnForm INTEGER NOT NULL DEFAULT 0,
                FormOrder INTEGER NOT NULL DEFAULT 0,
                FormWidth TEXT NOT NULL DEFAULT '',
                FormHeight TEXT NOT NULL DEFAULT '',
                FormX TEXT NOT NULL DEFAULT '',
                FormY TEXT NOT NULL DEFAULT '',
                FormLabelGap TEXT NOT NULL DEFAULT '',
                FormLeadingGap TEXT NOT NULL DEFAULT '',
                Type TEXT NOT NULL DEFAULT 'Number',
                DecimalPlaces INTEGER NOT NULL DEFAULT 0,
                Hidden INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY ("Group", Name)
            )
            """);
        PropertyNameColumn.UseName(connection, null, "DefaultProperty");
        EnsurePropertyColumns(connection, "DefaultProperty");
        JobSqlite.RequireColumns(
            connection,
            null,
            "DefaultProperty",
            "Group",
            "Name",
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
            "InputUnits",
            "OnForm",
            "FormOrder",
            "FormWidth",
            "FormHeight",
            "FormX",
            "FormY",
            "FormLabelGap",
            "FormLeadingGap",
            "Type",
            "DecimalPlaces",
            "Hidden");
        SeedDefaultProperties(connection);
        EnsureToolBag(connection);
    }

    public IReadOnlyList<PropertyRecord> ReadTypeProperties(string? type)
    {
        using var connection = Open();
        return QueryProperties(connection, GroupsForType(type));
    }

    private static int InsertDefaultRow(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        PropertyRecord row)
    {
        var label = (row.Name ?? "").Trim();
        var group = row.Group ?? "";
        var type = row.Type ?? "";
        if (label.Length == 0
            || !IsKnownGroup(group)
            || GeometryPrimitive.Is(label)
            || !AcceptsType(type))
            return 0;

        var existing = connection.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM DefaultProperty
            WHERE "Group" = @Group AND Name = @Name
            """,
            new { Group = group, Name = label },
            transaction);
        if (existing != 0)
            return 0;

        return connection.Execute(
            """
            INSERT INTO DefaultProperty (
                "Group", Name, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits,
                OnForm, FormOrder, FormWidth, FormHeight, FormX, FormY, FormLabelGap, FormLeadingGap,
                Type, DecimalPlaces, Hidden)
            VALUES (
                @Group, @Name, @ValueType, '', @Formula, @Input,
                '', @Units, @OrderIndex, '', @Locked, @AdvancedGroup, @InputUnits,
                @OnForm, @FormOrder, @FormWidth, @FormHeight, @FormX, @FormY, @FormLabelGap, @FormLeadingGap,
                @Type, @DecimalPlaces, @Hidden)
            """,
            new
            {
                Group = group,
                Name = label,
                ValueType = StoredValueType(type),
                Formula = row.Formula ?? "",
                Input = row.Input,
                Units = row.Units ?? "",
                OrderIndex = row.OrderIndex,
                Locked = row.Locked ? 1 : 0,
                AdvancedGroup = row.AdvancedGroup ?? "",
                InputUnits = row.InputUnits ?? "",
                OnForm = row.OnForm,
                FormOrder = row.FormOrder,
                FormWidth = row.FormWidth ?? "",
                FormHeight = row.FormHeight ?? "",
                FormX = row.FormX ?? "",
                FormY = row.FormY ?? "",
                FormLabelGap = row.FormLabelGap ?? "",
                FormLeadingGap = row.FormLeadingGap ?? "",
                Type = type,
                DecimalPlaces = row.DecimalPlaces,
                Hidden = row.Hidden
            },
            transaction);
    }

    private static int DeleteDefaultRow(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string group,
        string label)
    {
        return connection.Execute(
            """
            DELETE FROM DefaultProperty
            WHERE "Group" = @Group AND Name = @Name
            """,
            new
            {
                Group = group ?? "",
                Name = label ?? ""
            },
            transaction);
    }

    private static string StoredValueType(string? type)
    {
        return string.Equals(type, TypeText, StringComparison.Ordinal) ? TypeText : TypeNumber;
    }

    private static List<PropertyRecord> QueryProperties(
        SqliteConnection connection,
        IReadOnlyList<string> groups)
    {
        if (groups.Count == 0)
            return new List<PropertyRecord>();

        var sql = """
            SELECT "Group",
                   AdvancedGroup,
                   Name,
                   ValueType,
                   Formula,
                   Input,
                   InputCondition,
                   Units,
                   OrderIndex,
                   FormPlacement,
                   Locked,
                   InputUnits,
                   OnForm,
                   FormOrder,
                   FormWidth,
                   FormHeight,
                   FormX,
                   FormY,
                   FormLabelGap,
                   FormLeadingGap,
                   Type,
                   DecimalPlaces,
                   Hidden
            FROM DefaultProperty
            WHERE "Group" IN @Groups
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
                Name
            """;
        var rows = connection.Query<PropertyStored>(sql, new { Groups = groups });
        var records = new List<PropertyRecord>();
        foreach (var row in rows)
            records.Add(MapProperty(row));

        return records;
    }

    private static PropertyRecord MapProperty(PropertyStored row)
    {
        return new PropertyRecord
        {
            Group = row.Group ?? "",
            AdvancedGroup = row.AdvancedGroup ?? "",
            InputUnits = row.InputUnits ?? "",
            Name = row.Name ?? "",
            ValueType = row.ValueType ?? "",
            Formula = row.Formula ?? "",
            Input = PropertyRecord.Clamp(row.Input),
            InputCondition = row.InputCondition ?? "",
            Units = row.Units ?? "",
            OrderIndex = PropertyRecord.Clamp(row.OrderIndex),
            FormPlacement = row.FormPlacement ?? "",
            OnForm = PropertyRecord.Clamp(row.OnForm),
            FormOrder = PropertyRecord.Clamp(row.FormOrder),
            FormWidth = row.FormWidth ?? "",
            FormHeight = row.FormHeight ?? "",
            FormX = row.FormX ?? "",
            FormY = row.FormY ?? "",
            FormLabelGap = row.FormLabelGap ?? "",
            FormLeadingGap = row.FormLeadingGap ?? "",
            Type = row.Type ?? "",
            DecimalPlaces = PropertyRecord.Clamp(row.DecimalPlaces),
            Hidden = PropertyRecord.Clamp(row.Hidden),
            Locked = row.Locked != 0
        };
    }

    private sealed class PropertyStored
    {
        public string? Group { get; set; }

        public string? AdvancedGroup { get; set; }

        public string? InputUnits { get; set; }

        public string? Name { get; set; }

        public string? ValueType { get; set; }

        public string? Formula { get; set; }

        public long Input { get; set; }

        public string? InputCondition { get; set; }

        public string? Units { get; set; }

        public long OrderIndex { get; set; }

        public string? FormPlacement { get; set; }

        public long OnForm { get; set; }

        public long FormOrder { get; set; }

        public string? FormWidth { get; set; }

        public string? FormHeight { get; set; }

        public string? FormX { get; set; }

        public string? FormY { get; set; }

        public string? FormLabelGap { get; set; }

        public string? FormLeadingGap { get; set; }

        public string? Type { get; set; }

        public long DecimalPlaces { get; set; }

        public long Hidden { get; set; }

        public long Locked { get; set; }
    }
}
