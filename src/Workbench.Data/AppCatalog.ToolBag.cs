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
                PRIMARY KEY (ToolId, Name)
            )
            """);
        PropertyNameColumn.UseName(connection, null, "ToolBag");
        EnsurePropertyColumns(connection, "ToolBag");
        JobSqlite.RequireColumns(
            connection,
            null,
            "ToolBag",
            "ToolId",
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
                ToolId, Name, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits,
                OnForm, FormOrder, FormWidth, FormHeight, FormX, FormY, FormLabelGap, FormLeadingGap,
                Type, DecimalPlaces, Hidden)
            SELECT @ToolId, Name, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits,
                OnForm, FormOrder, FormWidth, FormHeight, FormX, FormY, FormLabelGap, FormLeadingGap,
                Type, DecimalPlaces, Hidden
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

    private static List<PropertyRecord> ReadBag(SqliteConnection connection, string toolId)
    {
        var rows = connection.Query<PropertyStored>(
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
            WHERE ToolId = @ToolId
            ORDER BY OrderIndex, Name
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
