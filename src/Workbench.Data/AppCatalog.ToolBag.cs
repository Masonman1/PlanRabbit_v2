using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class AppCatalog
{
    private static void EnsureToolBag(SqliteConnection connection)
    {
        if (JobSqlite.TableExists(connection, "ToolBag"))
        {
            var label = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM pragma_table_info('ToolBag') WHERE name = 'Label'");
            if (label == 0)
                connection.Execute("DROP TABLE ToolBag");
        }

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

        connection.Execute(
            """
            INSERT INTO ToolBag (
                ToolId, Label, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked)
            SELECT @ToolId, Label, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked
            FROM DefaultProperty
            """,
            new { ToolId = toolId },
            transaction);
    }

    public IReadOnlyList<PropertyRecord> ReadToolProperties(string toolId)
    {
        using var connection = Open();
        if (CustomTool(connection, null, toolId))
            return ReadBag(connection, toolId);

        return ReadStored(connection);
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
            SELECT Label,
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

    public string? AddToolBagRow(string toolId, string? label = null)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (!CustomTool(connection, transaction, toolId))
        {
            transaction.Commit();
            return null;
        }

        var labels = connection.Query<string>(
            "SELECT Label FROM ToolBag WHERE ToolId = @ToolId",
            new { ToolId = toolId },
            transaction).ToHashSet(StringComparer.Ordinal);
        string stored;
        if (label is null)
        {
            stored = NextLabel(labels);
        }
        else
        {
            stored = label.Trim();
            if (stored.Length == 0 || labels.Contains(stored) || ProtectedLabel(stored))
            {
                transaction.Commit();
                return null;
            }
        }

        var inserted = connection.Execute(
            """
            INSERT INTO ToolBag (
                ToolId, Label, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked)
            VALUES (@ToolId, @Label, '', '', '', 0, '', '', 0, '', 0)
            """,
            new { ToolId = toolId, Label = stored },
            transaction);
        transaction.Commit();
        return inserted == 1 ? stored : null;
    }

    public bool WriteToolBagRow(string toolId, string key, PropertyRecord row)
    {
        if (row is null)
            return false;

        var current = key ?? "";
        var label = row.Label ?? "";
        if (string.IsNullOrEmpty(toolId) || current.Length == 0 || label.Length == 0)
            return false;

        if (ProtectedLabel(current) || ProtectedLabel(label))
            return false;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (!CustomTool(connection, transaction, toolId))
        {
            transaction.Commit();
            return false;
        }

        var stored = connection.QuerySingleOrDefault<PropertyLock>(
            """
            SELECT Label, Locked
            FROM ToolBag
            WHERE ToolId = @ToolId AND Label = @Label
            """,
            new { ToolId = toolId, Label = current },
            transaction);
        if (stored is null)
        {
            transaction.Commit();
            return false;
        }

        var renamed = !string.Equals(stored.Label ?? "", label, StringComparison.Ordinal);
        if (renamed)
        {
            if (stored.Locked != 0)
            {
                transaction.Commit();
                return false;
            }

            var taken = connection.ExecuteScalar<long>(
                """
                SELECT COUNT(*)
                FROM ToolBag
                WHERE ToolId = @ToolId AND Label = @Label
                """,
                new { ToolId = toolId, Label = label },
                transaction);
            if (taken != 0)
            {
                transaction.Commit();
                return false;
            }
        }

        var updated = connection.Execute(
            """
            UPDATE ToolBag
            SET Label = @Label,
                ValueType = @ValueType,
                Formula = @Formula,
                Input = @Input,
                InputCondition = @InputCondition,
                Units = @Units,
                OrderIndex = @OrderIndex,
                FormPlacement = @FormPlacement,
                Locked = @Locked
            WHERE ToolId = @ToolId
              AND Label = @Current
              AND (@Renamed = 0 OR Locked = 0)
            """,
            new
            {
                ToolId = toolId,
                Current = current,
                Label = label,
                ValueType = row.ValueType ?? "",
                Formula = row.Formula ?? "",
                Input = row.Input,
                InputCondition = row.InputCondition ?? "",
                Units = row.Units ?? "",
                OrderIndex = row.OrderIndex,
                FormPlacement = row.FormPlacement ?? "",
                Locked = row.Locked ? 1 : 0,
                Renamed = renamed ? 1 : 0
            },
            transaction);
        if (updated == 1 && renamed)
            RewriteToolFormulas(connection, transaction, toolId, current, label);

        transaction.Commit();
        return updated == 1;
    }

    public void RewriteToolBagLabel(string toolId, string previous, string next)
    {
        var oldName = previous ?? "";
        var newName = next ?? "";
        if (string.IsNullOrEmpty(toolId) || oldName.Length == 0 || newName.Length == 0)
            return;

        if (string.Equals(oldName, newName, StringComparison.Ordinal))
            return;

        if (ProtectedLabel(oldName) || ProtectedLabel(newName))
            return;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (!CustomTool(connection, transaction, toolId))
        {
            transaction.Commit();
            return;
        }

        RewriteToolFormulas(connection, transaction, toolId, oldName, newName);
        transaction.Commit();
    }

    private static void RewriteToolFormulas(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string? toolId,
        string previous,
        string next)
    {
        var rows = toolId is null
            ? connection.Query<ToolFormula>(
                "SELECT ToolId, Label, Formula FROM ToolBag",
                transaction: transaction).ToList()
            : connection.Query<ToolFormula>(
                "SELECT ToolId, Label, Formula FROM ToolBag WHERE ToolId = @ToolId",
                new { ToolId = toolId },
                transaction).ToList();
        foreach (var row in rows)
        {
            if (string.IsNullOrEmpty(row.ToolId) || string.IsNullOrEmpty(row.Label))
                continue;

            var rewritten = ReplacePropertyLabel(row.Formula ?? "", previous, next);
            if (string.Equals(rewritten, row.Formula ?? "", StringComparison.Ordinal))
                continue;

            connection.Execute(
                """
                UPDATE ToolBag
                SET Formula = @Formula
                WHERE ToolId = @ToolId AND Label = @Label
                """,
                new { row.ToolId, row.Label, Formula = rewritten },
                transaction);
        }
    }

    public bool DeleteToolBagRow(string toolId, string key)
    {
        var current = key ?? "";
        if (string.IsNullOrEmpty(toolId) || current.Length == 0 || ProtectedLabel(current))
            return false;

        using var connection = Open();
        if (!CustomTool(connection, null, toolId))
            return false;

        var deleted = connection.Execute(
            """
            DELETE FROM ToolBag
            WHERE ToolId = @ToolId AND Label = @Label AND Locked = 0
            """,
            new { ToolId = toolId, Label = current });
        return deleted == 1;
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

    private sealed class ToolFormula
    {
        public string? ToolId { get; set; }

        public string? Label { get; set; }

        public string? Formula { get; set; }
    }
}
