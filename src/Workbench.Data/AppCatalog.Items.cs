using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class AppCatalog
{
    public void SaveItemTemplate(string templateId, IReadOnlyDictionary<string, string> values)
    {
        if (string.IsNullOrWhiteSpace(templateId))
            return;

        if (values is null)
            throw new ArgumentNullException(nameof(values));

        var rows = new List<ItemBagRow>();
        foreach (var entry in values)
        {
            if (string.IsNullOrEmpty(entry.Key) || entry.Value is null)
                continue;

            rows.Add(new ItemBagRow
            {
                PropertyKey = entry.Key,
                Value = entry.Value
            });
        }

        using (var connection = Open())
        {
            using var transaction = connection.BeginTransaction();
            connection.Execute(
                """
                INSERT INTO ItemTemplate (Id)
                VALUES (@Id)
                ON CONFLICT(Id) DO NOTHING
                """,
                new { Id = templateId },
                transaction);
            foreach (var row in rows)
            {
                connection.Execute(
                    """
                    INSERT INTO ItemTemplateBag (TemplateId, PropertyKey, Value)
                    VALUES (@TemplateId, @PropertyKey, @Value)
                    ON CONFLICT(TemplateId, PropertyKey) DO UPDATE SET Value = excluded.Value
                    """,
                    new { TemplateId = templateId, row.PropertyKey, row.Value },
                    transaction);
            }

            transaction.Commit();
        }

        PushLive(templateId, rows);
    }

    private static void EnsureItems(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS ItemTemplate (
                Id TEXT PRIMARY KEY NOT NULL
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS ItemTemplateBag (
                TemplateId TEXT NOT NULL,
                PropertyKey TEXT NOT NULL,
                Value TEXT NOT NULL,
                PRIMARY KEY (TemplateId, PropertyKey)
            )
            """);
    }

    private void PushLive(string templateId, List<ItemBagRow> rows)
    {
        if (rows.Count == 0)
            return;

        foreach (var store in new AppStore(this).List())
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
                if (!JobStore.CanOpen(jobPath))
                    continue;

                try
                {
                    PushJob(jobPath, templateId, rows);
                }
                catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException)
                {
                }
            }
        }
    }

    private static void PushJob(string jobPath, string templateId, List<ItemBagRow> rows)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(jobPath, "project.sqlite"),
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 1
        };
        using var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();
        foreach (var row in rows)
        {
            connection.Execute(
                """
                INSERT INTO ItemBag (ItemId, PropertyKey, Value)
                SELECT Id, @PropertyKey, @Value
                FROM Item
                WHERE TemplateId = @TemplateId
                ON CONFLICT(ItemId, PropertyKey) DO UPDATE SET Value = excluded.Value
                """,
                new { TemplateId = templateId, row.PropertyKey, row.Value },
                transaction);
        }

        transaction.Commit();
    }

    private sealed class ItemBagRow
    {
        public string PropertyKey { get; set; } = "";

        public string Value { get; set; } = "";
    }
}
