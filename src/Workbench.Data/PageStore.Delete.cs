using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class PageStore
{
    public string Delete(string pageId)
    {
        if (!JobStore.IsOpen || string.IsNullOrEmpty(JobStore.OpenFolder))
            throw new InvalidOperationException("A job is not open.");

        if (string.IsNullOrEmpty(pageId))
            throw new ArgumentException("A page is required.");

        var folder = JobStore.OpenFolder;
        if (!JobStore.IsComplete(folder))
            throw new ArgumentException("Incomplete job folder is refused.");

        using var connection = Connect(folder);
        using var transaction = connection.BeginTransaction();
        if (!TableExists(connection, transaction, "Page"))
            throw new InvalidOperationException("Page is not stored.");

        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM Page WHERE Id = @pageId",
            new { pageId },
            transaction);
        if (count == 0)
            throw new InvalidOperationException("Page is not stored.");

        var filePath = connection.ExecuteScalar<string>(
            "SELECT FilePath FROM Page WHERE Id = @pageId",
            new { pageId },
            transaction) ?? "";

        RemoveGeometry(connection, transaction, pageId);
        var removed = connection.Execute(
            "DELETE FROM Page WHERE Id = @pageId",
            new { pageId },
            transaction);
        if (removed != 1)
            throw new InvalidOperationException("Page was not removed.");

        transaction.Commit();
        return filePath;
    }

    // Same last-section rule as GeometryStore.DeleteSection: the instance and its bag go only when no section remains.
    private static void RemoveGeometry(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string pageId)
    {
        if (!TableExists(connection, transaction, "GeometrySection"))
            return;

        var sections = connection.Query<SectionDeleteRow>(
            "SELECT Id, InstanceId FROM GeometrySection WHERE PageId = @pageId",
            new { pageId },
            transaction).AsList();

        var points = TableExists(connection, transaction, "GeometryPoint");
        var flags = TableExists(connection, transaction, "GeometryEdgeFlag");
        foreach (var section in sections)
        {
            if (points)
            {
                connection.Execute(
                    "DELETE FROM GeometryPoint WHERE SectionId = @Id",
                    new { section.Id },
                    transaction);
            }

            if (flags)
            {
                connection.Execute(
                    "DELETE FROM GeometryEdgeFlag WHERE SectionId = @Id",
                    new { section.Id },
                    transaction);
            }
        }

        connection.Execute(
            "DELETE FROM GeometrySection WHERE PageId = @pageId",
            new { pageId },
            transaction);

        var bags = TableExists(connection, transaction, "GeometryBag");
        var instances = TableExists(connection, transaction, "GeometryInstance");
        foreach (var instanceId in InstanceIds(sections))
        {
            var remaining = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM GeometrySection WHERE InstanceId = @instanceId",
                new { instanceId },
                transaction);
            if (remaining != 0)
                continue;

            if (bags)
            {
                connection.Execute(
                    "DELETE FROM GeometryBag WHERE InstanceId = @instanceId",
                    new { instanceId },
                    transaction);
            }

            if (instances)
            {
                connection.Execute(
                    "DELETE FROM GeometryInstance WHERE Id = @instanceId",
                    new { instanceId },
                    transaction);
            }
        }
    }

    private static List<string> InstanceIds(List<SectionDeleteRow> sections)
    {
        var ids = new List<string>();
        foreach (var section in sections)
        {
            var id = section.InstanceId ?? "";
            if (ids.Contains(id))
                continue;

            ids.Add(id);
        }

        return ids;
    }

    private static bool TableExists(SqliteConnection connection, SqliteTransaction transaction, string name)
    {
        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @Name",
            new { Name = name },
            transaction);
        return count != 0;
    }

    private static SqliteConnection Connect(string jobFolder)
    {
        // Foreign keys stay off so the page row can be removed while every other table stays unchanged.
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(jobFolder, "project.sqlite"),
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = false,
            Pooling = false,
            DefaultTimeout = 1
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    private sealed class SectionDeleteRow
    {
        public long Id { get; set; }

        public string InstanceId { get; set; } = "";
    }
}
