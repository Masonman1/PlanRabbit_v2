using Dapper;

namespace Workbench.Data;

public partial class GeometryStore
{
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

        DeleteInstancePages(connection, transaction, instanceId);
        connection.Execute(
            "DELETE FROM GeometryInstance WHERE Id = @instanceId",
            new { instanceId },
            transaction);
        transaction.Commit();
    }
}
