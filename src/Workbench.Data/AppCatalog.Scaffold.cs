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
        string name,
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
            SELECT Id, Kind, Name, SourceId, IsDefault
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

        var typed = (name ?? "").Trim();
        var custom = stored.IsDefault == 0;
        var storedName = custom
            ? (typed.Length == 0 ? (stored.Name ?? "") : typed)
            : (typed.Length == 0 ? FactoryName(stored.Kind) : typed);
        if (storedName.Length == 0)
        {
            transaction.Rollback();
            throw new InvalidOperationException("Tool is not stored.");
        }

        var updated = connection.Execute(
            custom
                ? """
                  UPDATE ToolTemplate
                  SET Name = @Name
                  WHERE Id = @Id AND IsDefault = 0
                  """
                : """
                  UPDATE ToolTemplate
                  SET Name = @Name
                  WHERE Id = @Id AND IsDefault <> 0
                  """,
            new { Name = storedName, stored.Id },
            transaction);
        if (updated == 0)
        {
            transaction.Rollback();
            throw new InvalidOperationException("Tool is not stored.");
        }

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

        foreach (var draft in rows)
        {
            if (draft?.Row is null)
            {
                transaction.Rollback();
                throw new InvalidOperationException("The value was not saved.");
            }

            var origin = string.IsNullOrEmpty(draft.Origin) ? (draft.Row.Label ?? "") : draft.Origin;
            var label = (draft.Row.Label ?? "").Trim();
            if (origin.Length == 0 || label.Length == 0)
                continue;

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
                        FormLeadingGap = @FormLeadingGap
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
                        FormLeadingGap = @FormLeadingGap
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

        transaction.Commit();
        tool.Name = storedName;
    }

    private static string FactoryName(string kind)
    {
        if (string.Equals(kind, ToolTemplate.LinearKind, StringComparison.OrdinalIgnoreCase))
            return ToolTemplate.LinearName;

        return "";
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
