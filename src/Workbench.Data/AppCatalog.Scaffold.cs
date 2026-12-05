using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppCatalog
{
    public const string ScaffoldName = "Name";

    public const string ScaffoldColor = "Color";

    public const string ScaffoldTakeoff = "Takeoff";

    public const string ScaffoldIncludeOnProposal = "IncludeOnProposal";

    public const string ScaffoldIsAlternate = "IsAlternate";

    internal void EnsureScaffoldingProperties(SqliteConnection connection)
    {
        foreach (var row in Seeds())
        {
            connection.Execute(
                """
                INSERT INTO PropertyKey (Key, Label, ValueType, Unit)
                SELECT @Key, @Label, @ValueType, @Unit
                WHERE NOT EXISTS (
                    SELECT 1 FROM PropertyKey WHERE Key = @Key
                )
                """,
                row);
        }
    }

    public IReadOnlyList<PropertyKey> LoadScaffoldingProperties()
    {
        var stored = LoadPropertyKeys();
        var rows = new List<PropertyKey>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var seed in Seeds())
        {
            foreach (var row in stored)
            {
                if (!string.Equals(row.Key, seed.Key, StringComparison.Ordinal))
                    continue;

                rows.Add(row);
                seen.Add(row.Key);
                break;
            }
        }

        foreach (var row in stored)
        {
            if (string.IsNullOrEmpty(row.Key) || !seen.Add(row.Key))
                continue;

            rows.Add(row);
        }

        return rows;
    }

    public Dictionary<string, string> ReadFormText(string toolId)
    {
        _ = toolId;
        var text = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var seed in Seeds())
            text[seed.Key] = "";

        return text;
    }

    public FormGrid ReadFormGrid(string toolId)
    {
        using var connection = Open();
        var row = connection.QuerySingleOrDefault<FormGrid>(
            """
            SELECT FormGridWidth AS Width, FormGridHeight AS Height
            FROM ToolTemplate
            WHERE Id = @Id
            """,
            new { Id = toolId ?? "" });
        return row ?? new FormGrid();
    }

    public void SaveTool(
        ToolTemplate tool,
        IReadOnlyList<PropertyDraft> rows,
        string formGridWidth,
        string formGridHeight)
    {
        if (tool is null || string.IsNullOrEmpty(tool.Id))
            throw new InvalidOperationException("Tool is not stored.");

        if (rows is null)
            throw new ArgumentNullException(nameof(rows));

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var stored = connection.QuerySingleOrDefault<ToolTemplate>(
            """
            SELECT Id, IsDefault, Kind
            FROM ToolTemplate
            WHERE Id = @Id
            """,
            new { tool.Id },
            transaction);
        if (stored is null)
        {
            transaction.Rollback();
            throw new InvalidOperationException("Tool is not stored.");
        }

        var custom = stored.IsDefault == 0;
        var groups = custom ? Array.Empty<string>() : GroupsForType(stored.Kind);
        connection.Execute(
            """
            UPDATE ToolTemplate
            SET FormGridWidth = @FormGridWidth,
                FormGridHeight = @FormGridHeight
            WHERE Id = @Id
            """,
            new
            {
                FormGridWidth = formGridWidth ?? "",
                FormGridHeight = formGridHeight ?? "",
                stored.Id
            },
            transaction);

        var updates = new List<PropertyDraft>();
        var inserts = new List<PropertyDraft>();
        foreach (var draft in rows)
        {
            if (draft?.Row is null)
            {
                transaction.Rollback();
                throw new InvalidOperationException("The value was not saved.");
            }

            var origin = draft.Origin ?? "";
            var label = (draft.Row.Label ?? "").Trim();
            if (label.Length == 0)
                continue;

            if (origin.Length == 0)
            {
                if (GeometryPrimitive.Is(label))
                    continue;

                if (!AcceptsType(draft.Row.Type)
                    || (!custom && !GroupListed(groups, draft.Row.Group)))
                {
                    transaction.Rollback();
                    throw new InvalidOperationException("The value was not saved.");
                }

                inserts.Add(draft);
                continue;
            }

            if (!AcceptsType(draft.Row.Type))
            {
                transaction.Rollback();
                throw new InvalidOperationException("The value was not saved.");
            }

            updates.Add(draft);
        }

        var removed = custom
            ? DeleteMissingToolBag(connection, transaction, stored.Id, updates)
            : DeleteMissingDefault(connection, transaction, groups, updates);
        if (!removed)
        {
            transaction.Rollback();
            throw new InvalidOperationException("The value was not saved.");
        }

        foreach (var draft in updates)
        {
            var origin = draft.Origin ?? "";
            var label = (draft.Row.Label ?? "").Trim();
            var count = custom
                ? connection.Execute(
                    """
                    UPDATE ToolBag
                    SET Label = @Label,
                        Formula = @Formula,
                        InputUnits = @InputUnits,
                        Units = @Units,
                        Locked = @Locked,
                        Input = @Input,
                        AdvancedGroup = @AdvancedGroup,
                        OrderIndex = @OrderIndex,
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
                    WHERE ToolId = @ToolId AND Label = @Origin
                    """,
                    new
                    {
                        Label = label,
                        Formula = draft.Row.Formula ?? "",
                        InputUnits = draft.Row.InputUnits ?? "",
                        Units = draft.Row.Units ?? "",
                        Locked = draft.Row.Locked ? 1 : 0,
                        Input = draft.Row.Input,
                        AdvancedGroup = draft.Row.AdvancedGroup ?? "",
                        OrderIndex = draft.Row.OrderIndex,
                        OnForm = draft.Row.OnForm,
                        FormOrder = draft.Row.FormOrder,
                        FormWidth = draft.Row.FormWidth ?? "",
                        FormHeight = draft.Row.FormHeight ?? "",
                        FormX = draft.Row.FormX ?? "",
                        FormY = draft.Row.FormY ?? "",
                        FormLabelGap = draft.Row.FormLabelGap ?? "",
                        FormLeadingGap = draft.Row.FormLeadingGap ?? "",
                        Type = draft.Row.Type ?? "",
                        DecimalPlaces = draft.Row.DecimalPlaces,
                        Hidden = draft.Row.Hidden,
                        ToolId = stored.Id,
                        Origin = origin
                    },
                    transaction)
                : connection.Execute(
                    """
                    UPDATE DefaultProperty
                    SET Label = @Label,
                        Formula = @Formula,
                        InputUnits = @InputUnits,
                        Units = @Units,
                        Locked = @Locked,
                        Input = @Input,
                        AdvancedGroup = @AdvancedGroup,
                        OrderIndex = @OrderIndex,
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
                    WHERE "Group" = @Group AND Label = @Origin
                    """,
                    new
                    {
                        Label = label,
                        Formula = draft.Row.Formula ?? "",
                        InputUnits = draft.Row.InputUnits ?? "",
                        Units = draft.Row.Units ?? "",
                        Locked = draft.Row.Locked ? 1 : 0,
                        Input = draft.Row.Input,
                        AdvancedGroup = draft.Row.AdvancedGroup ?? "",
                        OrderIndex = draft.Row.OrderIndex,
                        OnForm = draft.Row.OnForm,
                        FormOrder = draft.Row.FormOrder,
                        FormWidth = draft.Row.FormWidth ?? "",
                        FormHeight = draft.Row.FormHeight ?? "",
                        FormX = draft.Row.FormX ?? "",
                        FormY = draft.Row.FormY ?? "",
                        FormLabelGap = draft.Row.FormLabelGap ?? "",
                        FormLeadingGap = draft.Row.FormLeadingGap ?? "",
                        Type = draft.Row.Type ?? "",
                        DecimalPlaces = draft.Row.DecimalPlaces,
                        Hidden = draft.Row.Hidden,
                        Group = draft.Row.Group ?? "",
                        Origin = origin
                    },
                    transaction);
            if (count != 1)
            {
                transaction.Rollback();
                throw new InvalidOperationException("The value was not saved.");
            }
        }

        foreach (var draft in inserts)
        {
            var count = custom
                ? InsertToolBagRow(connection, transaction, stored.Id, draft.Row)
                : InsertDefaultRow(connection, transaction, draft.Row);
            if (count != 1)
            {
                transaction.Rollback();
                throw new InvalidOperationException("The value was not saved.");
            }
        }

        transaction.Commit();
    }

    private static bool DeleteMissingToolBag(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string toolId,
        IReadOnlyList<PropertyDraft> updates)
    {
        var stored = connection.Query<string>(
            """
            SELECT Label
            FROM ToolBag
            WHERE ToolId = @ToolId
            """,
            new { ToolId = toolId },
            transaction);
        foreach (var label in stored)
        {
            if (string.IsNullOrEmpty(label) || GeometryPrimitive.Is(label) || KeptOrigin(updates, label))
                continue;

            var count = connection.Execute(
                """
                DELETE FROM ToolBag
                WHERE ToolId = @ToolId AND Label = @Label
                """,
                new { ToolId = toolId, Label = label },
                transaction);
            if (count != 1)
                return false;
        }

        return true;
    }

    private static bool DeleteMissingDefault(
        SqliteConnection connection,
        SqliteTransaction transaction,
        IReadOnlyList<string> groups,
        IReadOnlyList<PropertyDraft> updates)
    {
        if (groups is null || groups.Count == 0)
            return true;

        var stored = connection.Query<DefaultKey>(
            """
            SELECT "Group", Label
            FROM DefaultProperty
            WHERE "Group" IN @Groups
            """,
            new { Groups = groups },
            transaction);
        foreach (var row in stored)
        {
            var group = row.Group ?? "";
            var label = row.Label ?? "";
            if (label.Length == 0 || GeometryPrimitive.Is(label) || KeptDefault(updates, group, label))
                continue;

            if (DeleteDefaultRow(connection, transaction, group, label) != 1)
                return false;
        }

        return true;
    }

    private static int InsertToolBagRow(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string toolId,
        PropertyRecord row)
    {
        var label = (row.Label ?? "").Trim();
        var type = row.Type ?? "";
        if (string.IsNullOrEmpty(toolId)
            || label.Length == 0
            || GeometryPrimitive.Is(label)
            || !AcceptsType(type))
            return 0;

        var existing = connection.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM ToolBag
            WHERE ToolId = @ToolId AND Label = @Label
            """,
            new { ToolId = toolId, Label = label },
            transaction);
        if (existing != 0)
            return 0;

        return connection.Execute(
            """
            INSERT INTO ToolBag (
                ToolId, Label, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits,
                OnForm, FormOrder, FormWidth, FormHeight, FormX, FormY, FormLabelGap, FormLeadingGap,
                Type, DecimalPlaces, Hidden)
            VALUES (
                @ToolId, @Label, @ValueType, '', @Formula, @Input,
                '', @Units, @OrderIndex, '', @Locked, @AdvancedGroup, @InputUnits,
                @OnForm, @FormOrder, @FormWidth, @FormHeight, @FormX, @FormY, @FormLabelGap, @FormLeadingGap,
                @Type, @DecimalPlaces, @Hidden)
            """,
            new
            {
                ToolId = toolId,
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

    private static bool KeptOrigin(IReadOnlyList<PropertyDraft> updates, string label)
    {
        foreach (var draft in updates)
        {
            if (string.Equals(draft.Origin ?? "", label, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool KeptDefault(IReadOnlyList<PropertyDraft> updates, string group, string label)
    {
        foreach (var draft in updates)
        {
            if (!string.Equals(draft.Origin ?? "", label, StringComparison.Ordinal))
                continue;

            if (string.Equals(draft.Row?.Group ?? "", group, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool GroupListed(IReadOnlyList<string> groups, string? group)
    {
        if (groups is null)
            return false;

        foreach (var name in groups)
        {
            if (string.Equals(name, group ?? "", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private sealed class DefaultKey
    {
        public string? Group { get; set; }

        public string? Label { get; set; }
    }

    private static IEnumerable<PropertyKey> Seeds()
    {
        yield return Seed(ScaffoldName, "Name", "text");
        yield return Seed(ScaffoldColor, "Color", "color");
        yield return Seed(ScaffoldTakeoff, "Takeoff / Qty", "number");
        yield return Seed(ScaffoldIncludeOnProposal, "Include on Proposal", "bool");
        yield return Seed(ScaffoldIsAlternate, "Is Alternate?", "bool");
    }

    private static PropertyKey Seed(string key, string label, string valueType)
    {
        return new PropertyKey
        {
            Key = key,
            Label = label,
            ValueType = valueType,
            Unit = ""
        };
    }
}

public sealed class FormGrid
{
    public string Width { get; set; } = "";

    public string Height { get; set; } = "";
}
