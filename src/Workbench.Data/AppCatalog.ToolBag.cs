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
            WHERE ToolId = @ToolId AND Name = @Name
            """,
            new
            {
                ToolId = toolId,
                Name = label,
                Formula = formula ?? ""
            });
    }

    public PropertyRecord? ReadToolBagRow(string toolId, string label)
    {
        if (string.IsNullOrEmpty(toolId) || string.IsNullOrEmpty(label))
            return null;

        using var connection = Open();
        if (!CustomTool(connection, null, toolId))
            return null;

        var row = connection.QuerySingleOrDefault<PropertyStored>(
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
            new { ToolId = toolId, Name = label });
        return row is null ? null : MapProperty(row);
    }

    public int WriteToolBag(string toolId, PropertyRecord row, string column, string? previous = null)
    {
        if (string.IsNullOrEmpty(toolId) || row is null)
            return 0;

        var key = string.IsNullOrEmpty(previous) ? (row.Name ?? "") : previous;
        if (key.Length == 0)
            return 0;

        using var connection = Open();
        if (!CustomTool(connection, null, toolId))
            return 0;

        switch (column)
        {
            case "Name":
                var label = (row.Name ?? "").Trim();
                if (label.Length == 0)
                    return 0;

                return connection.Execute(
                    """
                    UPDATE ToolBag
                    SET Name = @Name
                    WHERE ToolId = @ToolId AND Name = @Key
                    """,
                    new
                    {
                        Name = label,
                        ToolId = toolId,
                        Key = key
                    });
            case "InputUnits":
                return connection.Execute(
                    """
                    UPDATE ToolBag
                    SET InputUnits = @InputUnits
                    WHERE ToolId = @ToolId AND Name = @Name
                    """,
                    new
                    {
                        InputUnits = row.InputUnits ?? "",
                        ToolId = toolId,
                        Name = key
                    });
            case "Units":
                return connection.Execute(
                    """
                    UPDATE ToolBag
                    SET Units = @Units
                    WHERE ToolId = @ToolId AND Name = @Name
                    """,
                    new
                    {
                        Units = row.Units ?? "",
                        ToolId = toolId,
                        Name = key
                    });
            case "Locked":
                return connection.Execute(
                    """
                    UPDATE ToolBag
                    SET Locked = @Locked
                    WHERE ToolId = @ToolId AND Name = @Name
                    """,
                    new
                    {
                        Locked = row.Locked ? 1 : 0,
                        ToolId = toolId,
                        Name = key
                    });
            case "Input":
                return connection.Execute(
                    """
                    UPDATE ToolBag
                    SET Input = @Input
                    WHERE ToolId = @ToolId AND Name = @Name
                    """,
                    new
                    {
                        Input = row.Input,
                        ToolId = toolId,
                        Name = key
                    });
            case "AdvancedGroup":
                return connection.Execute(
                    """
                    UPDATE ToolBag
                    SET AdvancedGroup = @AdvancedGroup
                    WHERE ToolId = @ToolId AND Name = @Name
                    """,
                    new
                    {
                        AdvancedGroup = row.AdvancedGroup ?? "",
                        ToolId = toolId,
                        Name = key
                    });
            default:
                return 0;
        }
    }

    public int WriteToolOrder(string toolId, IReadOnlyList<PropertyRecord> rows)
    {
        if (string.IsNullOrEmpty(toolId) || rows is null || rows.Count == 0)
            return 0;

        using var connection = Open();
        if (!CustomTool(connection, null, toolId))
            return 0;

        using var transaction = connection.BeginTransaction();
        var written = 0;
        foreach (var row in rows)
        {
            if (row is null || string.IsNullOrEmpty(row.Name))
            {
                transaction.Rollback();
                return 0;
            }

            var count = connection.Execute(
                """
                UPDATE ToolBag
                SET OrderIndex = @OrderIndex
                WHERE ToolId = @ToolId AND Name = @Name
                """,
                new
                {
                    OrderIndex = row.OrderIndex,
                    ToolId = toolId,
                    Name = row.Name
                },
                transaction);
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
