using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public partial class JobStore
{
    private readonly AppCatalog _catalog;

    public JobStore(AppCatalog catalog)
    {
        _catalog = catalog;
    }

    public JobStore()
        : this(new AppCatalog())
    {
    }

    public void CopyOnce(string jobPath)
    {
        if (string.IsNullOrWhiteSpace(jobPath) || !Directory.Exists(jobPath))
            throw new ArgumentException("Job folder does not exist.");

        var template = _catalog.LoadTemplate();
        if (template.Values.Count == 0 && template.Prices.Count == 0)
            return;

        InsertMissing(jobPath, template);
    }

    internal static bool CanOpen(string jobPath)
    {
        return File.Exists(Path.Combine(jobPath, "project.sqlite"))
            && Directory.Exists(Path.Combine(jobPath, "plans"))
            && Directory.Exists(Path.Combine(jobPath, "pages"));
    }

    private static void InsertMissing(string jobPath, JobBag template)
    {
        using var connection = JobSqlite.Open(jobPath, SqliteOpenMode.ReadWriteCreate);
        JobSqlite.RequireColumns(connection, null, "JobBag", "Key", "Value");
        JobSqlite.RequireColumns(connection, null, "JobPrice", "Key", "Value");

        using var transaction = connection.BeginTransaction();
        InsertMissing(
            connection,
            transaction,
            """
            INSERT INTO JobBag (Key, Value)
            VALUES (@Key, @Value)
            ON CONFLICT(Key) DO NOTHING
            """,
            template.Values);
        InsertMissing(
            connection,
            transaction,
            """
            INSERT INTO JobPrice (Key, Value)
            VALUES (@Key, @Value)
            ON CONFLICT(Key) DO NOTHING
            """,
            template.Prices);
        transaction.Commit();
    }

    private static void InsertMissing(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sql,
        Dictionary<string, string> rows)
    {
        foreach (var entry in rows)
        {
            if (string.IsNullOrEmpty(entry.Key) || entry.Value is null)
                continue;

            connection.Execute(
                sql,
                new { Key = entry.Key, Value = entry.Value },
                transaction);
        }
    }
}
