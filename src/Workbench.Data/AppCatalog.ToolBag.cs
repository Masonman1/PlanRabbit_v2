using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class AppCatalog
{
    private static void EnsureToolBag(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS ToolBag (
                ToolId TEXT NOT NULL,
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
                PRIMARY KEY (ToolId, Label)
            )
            """);
    }

    private static void CopyDefaultBag(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string toolId)
    {
        if (string.IsNullOrEmpty(toolId))
            return;

        var kind = connection.ExecuteScalar<string>(
            """
            SELECT Kind
            FROM ToolTemplate
            WHERE Id = @Id
            """,
            new { Id = toolId },
            transaction);
        var groups = GroupsForType(kind);
        if (groups.Count == 0)
            return;

        connection.Execute(
            """
            INSERT INTO ToolBag (
                ToolId, Label, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup)
            SELECT @ToolId, Label, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup
            FROM DefaultProperty
            WHERE "Group" IN @Groups
            """,
            new { ToolId = toolId, Groups = groups },
            transaction);
    }

    public IReadOnlyList<PropertyRecord> ReadToolProperties(string toolId)
    {
        using var connection = Open();
        if (CustomTool(connection, null, toolId))
            return ReadBag(connection, toolId);

        var kind = connection.ExecuteScalar<string>(
            """
            SELECT Kind
            FROM ToolTemplate
            WHERE Id = @Id
            """,
            new { Id = toolId });
        return QueryProperties(connection, GroupsForType(kind));
    }

    public bool CustomToolBag(string toolId)
    {
        using var connection = Open();
        return CustomTool(connection, null, toolId);
    }

    public IReadOnlyList<PropertyRecord> ReadToolBag(string toolId)
    {
        using var connection = Open();
        if (!CustomTool(connection, null, toolId))
            return new List<PropertyRecord>();

        return ReadBag(connection, toolId);
    }

    public int UpdateToolBagFormula(string toolId, string label, string formula)
    {
        if (string.IsNullOrEmpty(toolId) || string.IsNullOrEmpty(label))
            return 0;

        using var connection = Open();
        if (!CustomTool(connection, null, toolId))
            return 0;

        return connection.Execute(
            """
            UPDATE ToolBag
            SET Formula = @Formula
            WHERE ToolId = @ToolId AND Label = @Label
            """,
            new
            {
                ToolId = toolId,
                Label = label,
                Formula = formula ?? ""
            });
    }

    public string ReadToolBagFormula(string toolId, string label)
    {
        if (string.IsNullOrEmpty(toolId) || string.IsNullOrEmpty(label))
            return "";

        using var connection = Open();
        var formula = connection.ExecuteScalar<string>(
            """
            SELECT Formula
            FROM ToolBag
            WHERE ToolId = @ToolId AND Label = @Label
            """,
            new { ToolId = toolId, Label = label });
        return formula ?? "";
    }

    private static List<PropertyRecord> ReadBag(SqliteConnection connection, string toolId)
    {
        var rows = connection.Query<PropertyStored>(
            """
            SELECT Label,
                   AdvancedGroup,
                   ValueType,
                   Formula,
                   Input,
                   InputCondition,
                   Units,
                   OrderIndex,
                   FormPlacement,
                   Locked
            FROM ToolBag
            WHERE ToolId = @ToolId
            ORDER BY OrderIndex, Label
            """,
            new { ToolId = toolId });
        var records = new List<PropertyRecord>();
        foreach (var row in rows)
            records.Add(MapProperty(row));

        return records;
    }

    private static bool CustomTool(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string toolId)
    {
        if (string.IsNullOrEmpty(toolId))
            return false;

        var count = connection.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM ToolTemplate
            WHERE Id = @Id AND IsDefault = 0
            """,
            new { Id = toolId },
            transaction);
        return count != 0;
    }
}
