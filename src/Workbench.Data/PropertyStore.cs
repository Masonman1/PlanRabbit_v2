using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public enum PropertyLevel
{
    Definition,
    Template,
    Instance
}

public sealed class PropertyTarget
{
    public PropertyLevel Level { get; init; }

    public string Id { get; init; } = "";

    public string JobFolder { get; init; } = "";
}

public sealed class DefinitionKey
{
    public PropertyTarget Target { get; init; } = new();

    public string Key { get; init; } = "";
}

public sealed class PropertyValue
{
    public string Name { get; init; } = "";

    public string Formula { get; init; } = "";

    public string InputUnits { get; init; } = "";

    public string Units { get; init; } = "";

    public string ValueType { get; init; } = "";

    public int Input { get; init; }

    public bool Locked { get; init; }

    public string AdvancedGroup { get; init; } = "";

    public int OrderIndex { get; init; }

    public string Type { get; init; } = "";

    public int DecimalPlaces { get; init; }

    public int Hidden { get; init; }

    public int OnForm { get; init; }

    public int FormOrder { get; init; }

    public string FormWidth { get; init; } = "";

    public string FormHeight { get; init; } = "";

    public string FormX { get; init; } = "";

    public string FormY { get; init; } = "";

    public string FormLabelGap { get; init; } = "";

    public string FormLeadingGap { get; init; } = "";

    public string InputCondition { get; init; } = "";

    public string FormPlacement { get; init; } = "";

    public string Label { get; init; } = "";

    public string Unit { get; init; } = "";
}

public sealed class PropertyStore
{
    public PropertyValue? Read(PropertyTarget target, string key)
    {
        if (target is null)
            throw new ArgumentNullException(nameof(target));

        if (string.IsNullOrEmpty(key))
            return null;

        switch (target.Level)
        {
            case PropertyLevel.Definition:
                return ReadDefinition(target.Id, key);
            case PropertyLevel.Template:
                return ReadTemplate(target.Id, key);
            case PropertyLevel.Instance:
                return ReadInstance(target, key);
            default:
                throw new InvalidOperationException("The target level is not a property level.");
        }
    }

    public IReadOnlyList<DefinitionKey> DefinitionKeys()
    {
        using var connection = new AppCatalog().Open();
        var rows = connection.Query<DefinitionKeyRow>(
            """
            SELECT "Group",
                   Name
            FROM DefaultProperty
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
            """);
        var keys = new List<DefinitionKey>();
        foreach (var row in rows)
        {
            var group = row.Group ?? "";
            var name = row.Name ?? "";
            if (group.Length == 0 || name.Length == 0)
                continue;

            keys.Add(new DefinitionKey
            {
                Target = new PropertyTarget
                {
                    Level = PropertyLevel.Definition,
                    Id = group
                },
                Key = name
            });
        }

        return keys;
    }

    public int WriteDefinition(PropertyTarget target, string key, PropertyValue value)
    {
        RequireLevel(target, PropertyLevel.Definition, "The target is not a definition.");
        if (value is null)
            throw new ArgumentNullException(nameof(value));

        if (string.IsNullOrEmpty(target.Id) || string.IsNullOrEmpty(key))
            return 0;

        using var connection = new AppCatalog().Open();
        using var transaction = connection.BeginTransaction();
        if (UpsertDefault(connection, transaction, target.Id, key, value) != 1
            || UpsertPropertyKey(connection, transaction, key, value) != 1)
        {
            transaction.Rollback();
            return 0;
        }

        transaction.Commit();
        return 1;
    }

    public IReadOnlyList<PropertyTarget> MatchingTemplates(PropertyTarget source)
    {
        if (source is null)
            throw new ArgumentNullException(nameof(source));

        if (source.Level != PropertyLevel.Definition || string.IsNullOrEmpty(source.Id) || !KnownGroup(source.Id))
            return Array.Empty<PropertyTarget>();

        using var connection = new AppCatalog().Open();
        var rows = connection.Query<TemplateRow>(
            """
            SELECT Id, Kind
            FROM ToolTemplate
            WHERE IsDefault = 0
            ORDER BY Id
            """);
        var targets = new List<PropertyTarget>();
        foreach (var row in rows)
        {
            var id = row.Id ?? "";
            if (id.Length == 0 || !GroupMatches(row.Kind, source.Id))
                continue;

            targets.Add(new PropertyTarget
            {
                Level = PropertyLevel.Template,
                Id = id
            });
        }

        return targets;
    }

    public int Push(PropertyTarget source, string key, PropertyTarget destination)
    {
        if (source is null)
            throw new ArgumentNullException(nameof(source));

        if (destination is null)
            throw new ArgumentNullException(nameof(destination));

        key ??= "";
        if (source.Level != PropertyLevel.Definition
            || destination.Level != PropertyLevel.Template
            || string.IsNullOrEmpty(source.Id)
            || string.IsNullOrEmpty(destination.Id)
            || !KnownGroup(source.Id))
            return 0;

        var allowed = false;
        foreach (var match in MatchingTemplates(source))
        {
            if (string.Equals(match.Id, destination.Id, StringComparison.Ordinal))
            {
                allowed = true;
                break;
            }
        }

        if (!allowed)
            return 0;

        using var connection = new AppCatalog().Open();
        using var transaction = connection.BeginTransaction();
        var expected = connection.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM DefaultProperty
            WHERE "Group" = @Group AND (@Key = '' OR Name = @Key)
            """,
            new
            {
                Group = source.Id,
                Key = key
            },
            transaction);
        if (expected == 0)
        {
            transaction.Rollback();
            return 0;
        }

        connection.Execute(
            """
            INSERT INTO ToolBag (
                ToolId, Name, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits,
                OnForm, FormOrder, FormWidth, FormHeight, FormX, FormY, FormLabelGap, FormLeadingGap,
                Type, DecimalPlaces, Hidden)
            SELECT @ToolId, Name, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits,
                OnForm, FormOrder, FormWidth, FormHeight, FormX, FormY, FormLabelGap, FormLeadingGap,
                Type, DecimalPlaces, Hidden
            FROM DefaultProperty
            WHERE "Group" = @Group AND (@Key = '' OR Name = @Key)
            ON CONFLICT(ToolId, Name) DO UPDATE SET
                ValueType = excluded.ValueType,
                Unit = excluded.Unit,
                Formula = excluded.Formula,
                Input = excluded.Input,
                InputCondition = excluded.InputCondition,
                Units = excluded.Units,
                OrderIndex = excluded.OrderIndex,
                FormPlacement = excluded.FormPlacement,
                Locked = excluded.Locked,
                AdvancedGroup = excluded.AdvancedGroup,
                InputUnits = excluded.InputUnits,
                OnForm = excluded.OnForm,
                FormOrder = excluded.FormOrder,
                FormWidth = excluded.FormWidth,
                FormHeight = excluded.FormHeight,
                FormX = excluded.FormX,
                FormY = excluded.FormY,
                FormLabelGap = excluded.FormLabelGap,
                FormLeadingGap = excluded.FormLeadingGap,
                Type = excluded.Type,
                DecimalPlaces = excluded.DecimalPlaces,
                Hidden = excluded.Hidden
            """,
            new
            {
                ToolId = destination.Id,
                Group = source.Id,
                Key = key
            },
            transaction);
        transaction.Commit();
        return (int)expected;
    }

    public int DeleteDefinition(PropertyTarget target, string key)
    {
        if (target is null)
            throw new ArgumentNullException(nameof(target));

        if (target.Level != PropertyLevel.Definition
            || string.IsNullOrEmpty(target.Id)
            || string.IsNullOrEmpty(key))
            return 0;

        var stored = ReadDefinition(target.Id, key);
        if (stored is null
            || stored.Locked
            || GeometryPrimitive.Is(key)
            || GeometryPrimitive.Is(stored.Name))
            return 0;

        using var connection = new AppCatalog().Open();
        return connection.Execute(
            """
            DELETE FROM DefaultProperty
            WHERE "Group" = @Group AND Name = @Name
            """,
            new
            {
                Group = target.Id,
                Name = key
            });
    }

    public int WriteTemplate(PropertyTarget target, string key, PropertyValue value)
    {
        RequireLevel(target, PropertyLevel.Template, "The target is not a template.");
        if (value is null)
            throw new ArgumentNullException(nameof(value));

        if (string.IsNullOrEmpty(target.Id) || string.IsNullOrEmpty(key))
            return 0;

        using var connection = new AppCatalog().Open();
        using var transaction = connection.BeginTransaction();
        if (UpsertTool(connection, transaction, target.Id, key, value) != 1)
        {
            transaction.Rollback();
            return 0;
        }

        transaction.Commit();
        return 1;
    }

    public int WriteInstance(PropertyTarget target, string key, PropertyValue value)
    {
        RequireLevel(target, PropertyLevel.Instance, "The target is not an instance.");
        if (value is null)
            throw new ArgumentNullException(nameof(value));

        if (string.IsNullOrEmpty(target.Id) || string.IsNullOrEmpty(key))
            return 0;

        using var connection = JobSqlite.OpenJob(target.JobFolder);
        if (!JobSqlite.TableExists(connection, "GeometryBag"))
            return 0;

        return connection.Execute(
            """
            UPDATE GeometryBag
            SET Name = @Name,
                Formula = @Formula,
                InputUnits = @InputUnits,
                Units = @Units,
                Locked = @Locked,
                Input = @Input,
                AdvancedGroup = @AdvancedGroup,
                OrderIndex = @OrderIndex
            WHERE InstanceId = @InstanceId AND Name = @Name
            """,
            new
            {
                InstanceId = target.Id,
                Name = key,
                Formula = value.Formula ?? "",
                InputUnits = value.InputUnits ?? "",
                Units = value.Units ?? "",
                Locked = value.Locked ? 1 : 0,
                Input = value.Input,
                AdvancedGroup = value.AdvancedGroup ?? "",
                OrderIndex = value.OrderIndex
            });
    }

    private static PropertyValue? ReadDefinition(string group, string key)
    {
        using var connection = new AppCatalog().Open();
        var row = connection.QuerySingleOrDefault<BagRow>(
            """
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
            WHERE "Group" = @Group AND Name = @Name
            """,
            new { Group = group ?? "", Name = key });
        if (row is null)
            return null;

        var propertyKey = connection.QuerySingleOrDefault<KeyRow>(
            """
            SELECT Label, Unit
            FROM PropertyKey
            WHERE Key = @Key
            """,
            new { Key = key });
        return Map(row, propertyKey?.Label, propertyKey?.Unit);
    }

    private static PropertyValue? ReadTemplate(string toolId, string key)
    {
        using var connection = new AppCatalog().Open();
        var row = connection.QuerySingleOrDefault<BagRow>(
            """
            SELECT Name,
                   AdvancedGroup,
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
            FROM ToolBag
            WHERE ToolId = @ToolId AND Name = @Name
            """,
            new { ToolId = toolId ?? "", Name = key });
        return row is null ? null : Map(row, null, null);
    }

    private static PropertyValue? ReadInstance(PropertyTarget target, string key)
    {
        using var connection = JobSqlite.OpenJob(target.JobFolder);
        if (!JobSqlite.TableExists(connection, "GeometryBag"))
            return null;

        var row = connection.QuerySingleOrDefault<BagRow>(
            """
            SELECT Name,
                   Formula,
                   InputUnits,
                   Units,
                   Locked,
                   Input,
                   AdvancedGroup,
                   OrderIndex,
                   DecimalPlaces,
                   Type
            FROM GeometryBag
            WHERE InstanceId = @InstanceId AND Name = @Name
            """,
            new { InstanceId = target.Id ?? "", Name = key });
        return row is null ? null : Map(row, null, null);
    }

    private static int UpsertDefault(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string group,
        string key,
        PropertyValue value)
    {
        var updated = connection.Execute(
            """
            UPDATE DefaultProperty
            SET AdvancedGroup = @AdvancedGroup,
                ValueType = @ValueType,
                Formula = @Formula,
                Input = @Input,
                InputCondition = @InputCondition,
                Units = @Units,
                OrderIndex = @OrderIndex,
                FormPlacement = @FormPlacement,
                Locked = @Locked,
                InputUnits = @InputUnits,
                OnForm = @OnForm,
                FormOrder = @FormOrder,
                FormWidth = @FormWidth,
                FormHeight = @FormHeight,
                FormX = @FormX,
                FormY = @FormY,
                FormLabelGap = @FormLabelGap,
                FormLeadingGap = @FormLeadingGap,
                Type = @Type,
                DecimalPlaces = @DecimalPlaces,
                Hidden = @Hidden
            WHERE "Group" = @Group AND Name = @Name
            """,
            Bag(group, key, value),
            transaction);
        if (updated != 0)
            return updated;

        return connection.Execute(
            """
            INSERT INTO DefaultProperty (
                "Group", Name, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits,
                OnForm, FormOrder, FormWidth, FormHeight, FormX, FormY, FormLabelGap, FormLeadingGap,
                Type, DecimalPlaces, Hidden)
            VALUES (
                @Group, @Name, @ValueType, '', @Formula, @Input,
                @InputCondition, @Units, @OrderIndex, @FormPlacement, @Locked, @AdvancedGroup, @InputUnits,
                @OnForm, @FormOrder, @FormWidth, @FormHeight, @FormX, @FormY, @FormLabelGap, @FormLeadingGap,
                @Type, @DecimalPlaces, @Hidden)
            """,
            Bag(group, key, value),
            transaction);
    }

    private static int UpsertPropertyKey(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string key,
        PropertyValue value)
    {
        var row = new
        {
            Key = key,
            Label = value.Label ?? "",
            ValueType = value.ValueType ?? "",
            Unit = value.Unit ?? ""
        };
        var updated = connection.Execute(
            """
            UPDATE PropertyKey
            SET Label = @Label,
                ValueType = @ValueType,
                Unit = @Unit
            WHERE Key = @Key
            """,
            row,
            transaction);
        if (updated != 0)
            return updated;

        return connection.Execute(
            """
            INSERT INTO PropertyKey (Key, Label, ValueType, Unit)
            VALUES (@Key, @Label, @ValueType, @Unit)
            """,
            row,
            transaction);
    }

    private static int UpsertTool(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string toolId,
        string key,
        PropertyValue value)
    {
        var updated = connection.Execute(
            """
            UPDATE ToolBag
            SET AdvancedGroup = @AdvancedGroup,
                ValueType = @ValueType,
                Formula = @Formula,
                Input = @Input,
                InputCondition = @InputCondition,
                Units = @Units,
                OrderIndex = @OrderIndex,
                FormPlacement = @FormPlacement,
                Locked = @Locked,
                InputUnits = @InputUnits,
                OnForm = @OnForm,
                FormOrder = @FormOrder,
                FormWidth = @FormWidth,
                FormHeight = @FormHeight,
                FormX = @FormX,
                FormY = @FormY,
                FormLabelGap = @FormLabelGap,
                FormLeadingGap = @FormLeadingGap,
                Type = @Type,
                DecimalPlaces = @DecimalPlaces,
                Hidden = @Hidden
            WHERE ToolId = @ToolId AND Name = @Name
            """,
            Tool(toolId, key, value),
            transaction);
        if (updated != 0)
            return updated;

        return connection.Execute(
            """
            INSERT INTO ToolBag (
                ToolId, Name, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits,
                OnForm, FormOrder, FormWidth, FormHeight, FormX, FormY, FormLabelGap, FormLeadingGap,
                Type, DecimalPlaces, Hidden)
            VALUES (
                @ToolId, @Name, @ValueType, '', @Formula, @Input,
                @InputCondition, @Units, @OrderIndex, @FormPlacement, @Locked, @AdvancedGroup, @InputUnits,
                @OnForm, @FormOrder, @FormWidth, @FormHeight, @FormX, @FormY, @FormLabelGap, @FormLeadingGap,
                @Type, @DecimalPlaces, @Hidden)
            """,
            Tool(toolId, key, value),
            transaction);
    }

    private static object Bag(string group, string key, PropertyValue value)
    {
        return new
        {
            Group = group,
            Name = key,
            ValueType = value.ValueType ?? "",
            Formula = value.Formula ?? "",
            Input = value.Input,
            InputCondition = value.InputCondition ?? "",
            Units = value.Units ?? "",
            OrderIndex = value.OrderIndex,
            FormPlacement = value.FormPlacement ?? "",
            Locked = value.Locked ? 1 : 0,
            AdvancedGroup = value.AdvancedGroup ?? "",
            InputUnits = value.InputUnits ?? "",
            OnForm = value.OnForm,
            FormOrder = value.FormOrder,
            FormWidth = value.FormWidth ?? "",
            FormHeight = value.FormHeight ?? "",
            FormX = value.FormX ?? "",
            FormY = value.FormY ?? "",
            FormLabelGap = value.FormLabelGap ?? "",
            FormLeadingGap = value.FormLeadingGap ?? "",
            Type = value.Type ?? "",
            DecimalPlaces = value.DecimalPlaces,
            Hidden = value.Hidden
        };
    }

    private static object Tool(string toolId, string key, PropertyValue value)
    {
        return new
        {
            ToolId = toolId,
            Name = key,
            ValueType = value.ValueType ?? "",
            Formula = value.Formula ?? "",
            Input = value.Input,
            InputCondition = value.InputCondition ?? "",
            Units = value.Units ?? "",
            OrderIndex = value.OrderIndex,
            FormPlacement = value.FormPlacement ?? "",
            Locked = value.Locked ? 1 : 0,
            AdvancedGroup = value.AdvancedGroup ?? "",
            InputUnits = value.InputUnits ?? "",
            OnForm = value.OnForm,
            FormOrder = value.FormOrder,
            FormWidth = value.FormWidth ?? "",
            FormHeight = value.FormHeight ?? "",
            FormX = value.FormX ?? "",
            FormY = value.FormY ?? "",
            FormLabelGap = value.FormLabelGap ?? "",
            FormLeadingGap = value.FormLeadingGap ?? "",
            Type = value.Type ?? "",
            DecimalPlaces = value.DecimalPlaces,
            Hidden = value.Hidden
        };
    }

    private static PropertyValue Map(BagRow row, string? label, string? unit)
    {
        return new PropertyValue
        {
            Name = row.Name ?? "",
            Formula = row.Formula ?? "",
            InputUnits = row.InputUnits ?? "",
            Units = row.Units ?? "",
            ValueType = row.ValueType ?? "",
            Input = PropertyRecord.Clamp(row.Input),
            Locked = row.Locked != 0,
            AdvancedGroup = row.AdvancedGroup ?? "",
            OrderIndex = PropertyRecord.Clamp(row.OrderIndex),
            Type = row.Type ?? "",
            DecimalPlaces = PropertyRecord.Clamp(row.DecimalPlaces),
            Hidden = PropertyRecord.Clamp(row.Hidden),
            OnForm = PropertyRecord.Clamp(row.OnForm),
            FormOrder = PropertyRecord.Clamp(row.FormOrder),
            FormWidth = row.FormWidth ?? "",
            FormHeight = row.FormHeight ?? "",
            FormX = row.FormX ?? "",
            FormY = row.FormY ?? "",
            FormLabelGap = row.FormLabelGap ?? "",
            FormLeadingGap = row.FormLeadingGap ?? "",
            InputCondition = row.InputCondition ?? "",
            FormPlacement = row.FormPlacement ?? "",
            Label = label ?? "",
            Unit = unit ?? ""
        };
    }

    private static bool KnownGroup(string group)
    {
        foreach (var name in AppCatalog.KnownGroups)
        {
            if (string.Equals(name, group, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool GroupMatches(string? kind, string group)
    {
        foreach (var name in AppCatalog.GroupsForType(kind))
        {
            if (string.Equals(name, group, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static void RequireLevel(PropertyTarget target, PropertyLevel level, string message)
    {
        if (target is null)
            throw new ArgumentNullException(nameof(target));

        if (target.Level != level)
            throw new InvalidOperationException(message);
    }

    private sealed class TemplateRow
    {
        public string? Id { get; set; }

        public string? Kind { get; set; }
    }

    private sealed class DefinitionKeyRow
    {
        public string? Group { get; set; }

        public string? Name { get; set; }
    }

    private sealed class BagRow
    {
        public string? Name { get; set; }

        public string? AdvancedGroup { get; set; }

        public string? ValueType { get; set; }

        public string? Formula { get; set; }

        public long Input { get; set; }

        public string? InputCondition { get; set; }

        public string? Units { get; set; }

        public long OrderIndex { get; set; }

        public string? FormPlacement { get; set; }

        public long Locked { get; set; }

        public string? InputUnits { get; set; }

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
    }

    private sealed class KeyRow
    {
        public string? Label { get; set; }

        public string? Unit { get; set; }
    }
}
