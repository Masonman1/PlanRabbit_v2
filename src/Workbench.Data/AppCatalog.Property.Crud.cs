using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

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
                PRIMARY KEY ("Group", Label)
            )
            """);
        EnsurePropertyColumns(connection, "DefaultProperty");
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
            WHERE "Group" = @Group AND Label = @Label
            """,
            new { Group = group ?? "", Label = label ?? "" });
        return row is null ? null : MapProperty(row);
    }

    public int InsertDefaultProperty(PropertyRecord row)
    {
        if (row is null)
            throw new ArgumentNullException(nameof(row));

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var written = InsertDefaultRow(connection, transaction, row);
        if (written != 1)
        {
            transaction.Rollback();
            return 0;
        }

        transaction.Commit();
        return written;
    }

    public int DeleteDefaultProperty(string group, string label)
    {
        var stored = ReadDefaultProperty(group ?? "", label ?? "");
        if (stored is null
            || stored.Locked
            || GeometryPrimitive.Is(stored.Label)
            || GeometryPrimitive.Is(label))
            return 0;

        using var connection = Open();
        return DeleteDefaultRow(connection, null, stored.Group, stored.Label);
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
                    SET InputUnits = @InputUnits, Units = @Units
                    WHERE "Group" = @Group AND Label = @Label
                    """,
                    new
                    {
                        InputUnits = row.InputUnits ?? "",
                        Units = row.Units ?? "",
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
            case "Type":
                if (!AcceptsType(row.Type) || (row.Group ?? "").Length == 0 || (row.Label ?? "").Length == 0)
                    return 0;

                return connection.Execute(
                    """
                    UPDATE DefaultProperty
                    SET Type = @Type
                    WHERE "Group"=@Group AND Label=@Label
                    """,
                    new
                    {
                        Type = row.Type ?? "",
                        Group = row.Group ?? "",
                        Label = row.Label ?? ""
                    });
            case "DecimalPlaces":
                if ((row.Group ?? "").Length == 0 || (row.Label ?? "").Length == 0)
                    return 0;

                return connection.Execute(
                    """
                    UPDATE DefaultProperty
                    SET DecimalPlaces = @DecimalPlaces
                    WHERE "Group"=@Group AND Label=@Label
                    """,
                    new
                    {
                        row.DecimalPlaces,
                        Group = row.Group ?? "",
                        Label = row.Label ?? ""
                    });
            case "Hidden":
                if ((row.Group ?? "").Length == 0 || (row.Label ?? "").Length == 0)
                    return 0;

                return connection.Execute(
                    """
                    UPDATE DefaultProperty
                    SET Hidden = @Hidden
                    WHERE "Group"=@Group AND Label=@Label
                    """,
                    new
                    {
                        row.Hidden,
                        Group = row.Group ?? "",
                        Label = row.Label ?? ""
                    });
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

    private static int InsertDefaultRow(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        PropertyRecord row)
    {
        var label = (row.Label ?? "").Trim();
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
            WHERE "Group" = @Group AND Label = @Label
            """,
            new { Group = group, Label = label },
            transaction);
        if (existing != 0)
            return 0;

        return connection.Execute(
            """
            INSERT INTO DefaultProperty (
                "Group", Label, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits,
                OnForm, FormOrder, FormWidth, FormHeight, FormX, FormY, FormLabelGap, FormLeadingGap,
                Type, DecimalPlaces, Hidden)
            VALUES (
                @Group, @Label, @ValueType, '', @Formula, @Input,
                '', @Units, @OrderIndex, '', @Locked, @AdvancedGroup, @InputUnits,
                @OnForm, @FormOrder, @FormWidth, @FormHeight, @FormX, @FormY, @FormLabelGap, @FormLeadingGap,
                @Type, @DecimalPlaces, @Hidden)
            """,
            new
            {
                Group = group,
                Label = label,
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
            WHERE "Group" = @Group AND Label = @Label
            """,
            new
            {
                Group = group ?? "",
                Label = label ?? ""
            },
            transaction);
    }

    private static string StoredValueType(string? type)
    {
        return string.Equals(type, TypeText, StringComparison.Ordinal) ? TypeText : TypeNumber;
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

        public string? Label { get; set; }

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
