using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    public void DeleteSection(string instanceId, GeometrySection section)
    {
        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometrySection")
            || !JobSqlite.TableExists(connection, "GeometryPoint")
            || !JobSqlite.TableExists(connection, "GeometryEdgeFlag"))
            return;

        using var transaction = connection.BeginTransaction();

        var rows = connection.Query<StoredSectionRow>(
            "SELECT Id, PageId, Length, Closed FROM GeometrySection WHERE InstanceId = @instanceId ORDER BY Id",
            new { instanceId },
            transaction);

        long? match = null;
        foreach (var row in rows)
        {
            if (row.PageId != section.PageId || row.Length != section.Length || (row.Closed != 0) != section.Closed)
                continue;
            if (!SamePoints(connection, transaction, row.Id, section))
                continue;
            if (!SameFlags(connection, transaction, row.Id, section))
                continue;

            match = row.Id;
            break;
        }

        if (match is null)
            throw new InvalidOperationException("Section is not stored for this instance.");

        DeleteSectionRows(connection, transaction, match.Value);

        var remaining = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM GeometrySection WHERE InstanceId = @instanceId",
            new { instanceId },
            transaction);
        if (remaining == 0)
        {
            if (JobSqlite.TableExists(connection, transaction, "GeometryBag"))
            {
                connection.Execute(
                    "DELETE FROM GeometryBag WHERE InstanceId = @instanceId",
                    new { instanceId },
                    transaction);
            }

            if (JobSqlite.TableExists(connection, transaction, "GeometryInstance"))
            {
                connection.Execute(
                    "DELETE FROM GeometryInstance WHERE Id = @instanceId",
                    new { instanceId },
                    transaction);
            }
        }

        transaction.Commit();
    }

    public void DeletePageSections(string instanceId, string pageId)
    {
        if (string.IsNullOrEmpty(instanceId) || string.IsNullOrEmpty(pageId))
            throw new ArgumentException("A section page is required.");

        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometrySection"))
            return;

        using var transaction = connection.BeginTransaction();
        var ids = connection.Query<long>(
            "SELECT Id FROM GeometrySection WHERE InstanceId = @instanceId AND PageId = @pageId",
            new { instanceId, pageId },
            transaction).AsList();
        foreach (var sectionId in ids)
            DeleteSectionRows(connection, transaction, sectionId);

        transaction.Commit();
    }

    public void DeleteInstance(string instanceId)
    {
        if (string.IsNullOrEmpty(instanceId))
            throw new ArgumentException("An instance is required.");

        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometryInstance"))
            return;

        using var transaction = connection.BeginTransaction();
        var stored = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM GeometryInstance WHERE Id = @instanceId",
            new { instanceId },
            transaction);
        if (stored == 0)
            throw new InvalidOperationException("Instance is not stored.");

        EnsureInstancePage(connection, transaction);
        if (JobSqlite.TableExists(connection, transaction, "GeometrySection"))
        {
            var ids = connection.Query<long>(
                "SELECT Id FROM GeometrySection WHERE InstanceId = @instanceId",
                new { instanceId },
                transaction).AsList();
            foreach (var sectionId in ids)
                DeleteSectionRows(connection, transaction, sectionId);
        }

        if (JobSqlite.TableExists(connection, transaction, "GeometryBag"))
        {
            connection.Execute(
                "DELETE FROM GeometryBag WHERE InstanceId = @instanceId",
                new { instanceId },
                transaction);
        }
        connection.Execute(
            "DELETE FROM GeometryInstancePage WHERE InstanceId = @instanceId",
            new { instanceId },
            transaction);
        connection.Execute(
            "DELETE FROM GeometryInstance WHERE Id = @instanceId",
            new { instanceId },
            transaction);
        transaction.Commit();
    }

    private static void DeleteSectionRows(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long sectionId)
    {
        if (JobSqlite.TableExists(connection, transaction, "GeometryPoint"))
        {
            connection.Execute(
                "DELETE FROM GeometryPoint WHERE SectionId = @sectionId",
                new { sectionId },
                transaction);
        }

        if (JobSqlite.TableExists(connection, transaction, "GeometryEdgeFlag"))
        {
            connection.Execute(
                "DELETE FROM GeometryEdgeFlag WHERE SectionId = @sectionId",
                new { sectionId },
                transaction);
        }

        if (JobSqlite.TableExists(connection, transaction, "GeometrySection"))
        {
            connection.Execute(
                "DELETE FROM GeometrySection WHERE Id = @sectionId",
                new { sectionId },
                transaction);
        }
    }

    private static bool SamePoints(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long sectionId,
        GeometrySection section)
    {
        var stored = connection.Query<PointMatchRow>(
            "SELECT X, Y FROM GeometryPoint WHERE SectionId = @sectionId ORDER BY Ordinal",
            new { sectionId },
            transaction).AsList();
        if (stored.Count != section.Points.Count)
            return false;

        for (var i = 0; i < stored.Count; i++)
        {
            if (stored[i].X != section.Points[i].X || stored[i].Y != section.Points[i].Y)
                return false;
        }

        return true;
    }

    private static bool SameFlags(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long sectionId,
        GeometrySection section)
    {
        var stored = connection.Query<int>(
            "SELECT Flag FROM GeometryEdgeFlag WHERE SectionId = @sectionId ORDER BY Ordinal",
            new { sectionId },
            transaction).AsList();
        if (stored.Count != section.EdgeFlags.Count)
            return false;

        for (var i = 0; i < stored.Count; i++)
        {
            if ((stored[i] != 0) != section.EdgeFlags[i])
                return false;
        }

        return true;
    }

    private sealed class StoredSectionRow
    {
        public long Id { get; set; }

        public string PageId { get; set; } = "";

        public double Length { get; set; }

        public long Closed { get; set; }
    }

    private sealed class PointMatchRow
    {
        public double X { get; set; }

        public double Y { get; set; }
    }
}
