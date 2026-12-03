using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    public void DeleteSection(GeometrySection section)
    {
        if (section.Id <= 0 || string.IsNullOrEmpty(section.InstanceId))
            throw new InvalidOperationException("Section is not stored for this instance.");

        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometrySection")
            || !JobSqlite.TableExists(connection, "GeometryPoint")
            || !JobSqlite.TableExists(connection, "GeometryEdgeFlag"))
            return;

        using var transaction = connection.BeginTransaction();
        var instanceId = connection.QuerySingleOrDefault<string>(
            "SELECT InstanceId FROM GeometrySection WHERE Id = @id",
            new { id = section.Id },
            transaction);
        if (!string.Equals(instanceId, section.InstanceId, StringComparison.Ordinal))
            throw new InvalidOperationException("Section is not stored for this instance.");

        DeleteSectionRows(connection, transaction, section.Id);

        var remaining = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM GeometrySection WHERE InstanceId = @instanceId",
            new { instanceId = section.InstanceId },
            transaction);
        if (remaining == 0)
        {
            if (JobSqlite.TableExists(connection, transaction, "GeometryBag"))
            {
                connection.Execute(
                    "DELETE FROM GeometryBag WHERE InstanceId = @instanceId",
                    new { instanceId = section.InstanceId },
                    transaction);
            }

            if (JobSqlite.TableExists(connection, transaction, "GeometryInstance"))
            {
                connection.Execute(
                    "DELETE FROM GeometryInstance WHERE Id = @instanceId",
                    new { instanceId = section.InstanceId },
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
}
