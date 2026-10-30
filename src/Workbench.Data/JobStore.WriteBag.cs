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

    internal void PushMissing()
    {
        var template = _catalog.LoadTemplate();
        if (template.Values.Count == 0 && template.Prices.Count == 0)
            return;

        foreach (var store in new AppStore(_catalog).List())
        {
            if (string.IsNullOrWhiteSpace(store.Path) || !Directory.Exists(store.Path))
                continue;

            IEnumerable<string> children;
            try
            {
                children = Directory.EnumerateDirectories(store.Path, "*", SearchOption.TopDirectoryOnly).ToList();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var jobPath in children)
            {
                if (!CanOpen(jobPath))
                    continue;

                try
                {
                    InsertMissing(jobPath, template);
                }
                catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException)
                {
                }
            }
        }
    }

    internal static bool CanOpen(string jobPath)
    {
        return File.Exists(Path.Combine(jobPath, "project.sqlite"))
            && Directory.Exists(Path.Combine(jobPath, "plans"))
            && Directory.Exists(Path.Combine(jobPath, "pages"));
    }

    private static void InsertMissing(string jobPath, JobBag template)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(jobPath, "project.sqlite"),
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 1
        };
        using var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS JobBag (
                Key TEXT PRIMARY KEY NOT NULL,
                Value TEXT NOT NULL
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS JobPrice (
                Key TEXT PRIMARY KEY NOT NULL,
                Value TEXT NOT NULL
            )
            """);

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
