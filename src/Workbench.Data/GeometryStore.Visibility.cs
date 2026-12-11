using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class GeometryStore
{
    public string? WritePageVisible(string instanceId, string pageId, bool visible)
    {
        if (string.IsNullOrEmpty(instanceId) || string.IsNullOrEmpty(pageId))
            return "Instance is not stored.";

        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometryInstance"))
            return null;

        using var transaction = connection.BeginTransaction();
        EnsureInstancePage(connection, transaction);
        var missing = RequireInstance(connection, transaction, instanceId);
        if (missing is not null)
            return missing;

        UpsertPageVisible(connection, transaction, instanceId, pageId, visible);
        transaction.Commit();
        return null;
    }

    public string? WriteInstanceVisible(string instanceId, bool visible)
    {
        if (string.IsNullOrEmpty(instanceId))
            return "Instance is not stored.";

        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometryInstance")
            || !JobSqlite.TableExists(connection, "GeometrySection"))
            return null;

        using var transaction = connection.BeginTransaction();
        EnsureInstancePage(connection, transaction);
        var missing = RequireInstance(connection, transaction, instanceId);
        if (missing is not null)
            return missing;

        var pageIds = connection.Query<string>(
            """
            SELECT DISTINCT PageId
            FROM GeometrySection
            WHERE InstanceId = @instanceId
            """,
            new { instanceId },
            transaction).AsList();
        foreach (var pageId in pageIds)
        {
            if (string.IsNullOrEmpty(pageId))
                continue;

            UpsertPageVisible(connection, transaction, instanceId, pageId, visible);
        }

        transaction.Commit();
        return null;
    }

    public string? WritePageSectionsVisible(string pageId, bool visible)
    {
        if (string.IsNullOrEmpty(pageId))
            return "Instance is not stored.";

        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometrySection")
            || !JobSqlite.TableExists(connection, "GeometryInstance"))
            return null;

        using var transaction = connection.BeginTransaction();
        EnsureInstancePage(connection, transaction);
        var instanceIds = connection.Query<string>(
            """
            SELECT DISTINCT InstanceId
            FROM GeometrySection
            WHERE PageId = @pageId
            """,
            new { pageId },
            transaction).AsList();
        foreach (var instanceId in instanceIds)
        {
            if (string.IsNullOrEmpty(instanceId))
                continue;

            var missing = RequireInstance(connection, transaction, instanceId);
            if (missing is not null)
                return missing;

            UpsertPageVisible(connection, transaction, instanceId, pageId, visible);
        }

        transaction.Commit();
        return null;
    }

    public IReadOnlyList<(string InstanceId, string PageId, bool Visible)> ReadPageVisible()
    {
        using var connection = Open();
        // A job with no GeometryInstancePage table has no rows.
        if (!JobSqlite.TableExists(connection, "GeometryInstancePage"))
            return new List<(string InstanceId, string PageId, bool Visible)>();

        var rows = connection.Query<PageVisibleRow>(
            "SELECT InstanceId, PageId, Visible FROM GeometryInstancePage");
        var list = new List<(string InstanceId, string PageId, bool Visible)>();
        foreach (var row in rows)
        {
            if (string.IsNullOrEmpty(row.InstanceId) || string.IsNullOrEmpty(row.PageId))
                continue;

            list.Add((row.InstanceId, row.PageId, row.Visible != 0));
        }

        return list;
    }

    private static string? RequireInstance(SqliteConnection connection, SqliteTransaction transaction, string instanceId)
    {
        var stored = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM GeometryInstance WHERE Id = @instanceId",
            new { instanceId },
            transaction);
        if (stored != 1)
            return "Instance is not stored.";

        return null;
    }

    private static void UpsertPageVisible(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string instanceId,
        string pageId,
        bool visible)
    {
        connection.Execute(
            """
            INSERT INTO GeometryInstancePage (InstanceId, PageId, Visible)
            VALUES (@instanceId, @pageId, @visible)
            ON CONFLICT(InstanceId, PageId) DO UPDATE SET Visible = excluded.Visible
            """,
            new
            {
                instanceId,
                pageId,
                visible = visible ? 1 : 0
            },
            transaction);
    }

    private static void DeleteInstancePages(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string instanceId)
    {
        if (!JobSqlite.TableExists(connection, transaction, "GeometryInstancePage"))
            return;

        connection.Execute(
            "DELETE FROM GeometryInstancePage WHERE InstanceId = @instanceId",
            new { instanceId },
            transaction);
    }

    private sealed class PageVisibleRow
    {
        public string InstanceId { get; set; } = "";

        public string PageId { get; set; } = "";

        public long Visible { get; set; }
    }
}
