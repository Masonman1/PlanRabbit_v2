using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppCatalog
{
    public JobBag LoadTemplate()
    {
        using var connection = Open();
        var template = new JobBag();
        foreach (var row in connection.Query<ProjectRow>(
            "SELECT Key, Value FROM ProjectTemplate ORDER BY Key"))
            template.Values[row.Key] = row.Value;

        foreach (var row in connection.Query<ProjectRow>(
            "SELECT Key, Value FROM ProjectTemplatePrice ORDER BY Key"))
            template.Prices[row.Key] = row.Value;

        return template;
    }

    public void Save(JobBag template)
    {
        if (template is null)
            throw new ArgumentNullException(nameof(template));

        using (var connection = Open())
        {
            using var transaction = connection.BeginTransaction();
            Upsert(
                connection,
                transaction,
                """
                INSERT INTO ProjectTemplate (Key, Value)
                VALUES (@Key, @Value)
                ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value
                """,
                template.Values);
            Upsert(
                connection,
                transaction,
                """
                INSERT INTO ProjectTemplatePrice (Key, Value)
                VALUES (@Key, @Value)
                ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value
                """,
                template.Prices);
            transaction.Commit();
        }

        new JobStore(this).PushMissing();
    }

    private static void EnsureProject(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS ProjectTemplate (
                Key TEXT PRIMARY KEY NOT NULL,
                Value TEXT NOT NULL
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS ProjectTemplatePrice (
                Key TEXT PRIMARY KEY NOT NULL,
                Value TEXT NOT NULL
            )
            """);
    }

    private static void Upsert(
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

    private sealed class ProjectRow
    {
        public string Key { get; set; } = "";

        public string Value { get; set; } = "";
    }
}
