using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class Item
{
    private readonly string _databasePath;

    public Item(string databasePath)
    {
        _databasePath = databasePath;
    }

    public void Write(
        string id,
        string assemblyId,
        string templateId,
        IReadOnlyDictionary<string, string> values)
    {
        if (string.IsNullOrWhiteSpace(id)
            || string.IsNullOrWhiteSpace(assemblyId)
            || string.IsNullOrWhiteSpace(templateId))
            return;

        if (values is null)
            throw new ArgumentNullException(nameof(values));

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        connection.Execute(
            """
            INSERT INTO Item (Id, AssemblyId, TemplateId)
            VALUES (@Id, @AssemblyId, @TemplateId)
            ON CONFLICT(Id) DO UPDATE SET
                AssemblyId = excluded.AssemblyId,
                TemplateId = excluded.TemplateId
            """,
            new { Id = id, AssemblyId = assemblyId, TemplateId = templateId },
            transaction);

        foreach (var entry in values)
        {
            if (string.IsNullOrEmpty(entry.Key) || entry.Value is null)
                continue;

            connection.Execute(
                """
                INSERT INTO ItemBag (ItemId, PropertyKey, Value)
                VALUES (@ItemId, @PropertyKey, @Value)
                ON CONFLICT(ItemId, PropertyKey) DO UPDATE SET Value = excluded.Value
                """,
                new
                {
                    ItemId = id,
                    PropertyKey = entry.Key,
                    Value = entry.Value
                },
                transaction);
        }

        transaction.Commit();
    }

    private SqliteConnection Open()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        Ensure(connection);
        return connection;
    }

    private static void Ensure(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS Item (
                Id TEXT NOT NULL PRIMARY KEY,
                AssemblyId TEXT NOT NULL,
                TemplateId TEXT NOT NULL,
                FOREIGN KEY (AssemblyId) REFERENCES Assembly (Id) ON DELETE CASCADE
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS ItemBag (
                ItemId TEXT NOT NULL,
                PropertyKey TEXT NOT NULL,
                Value TEXT NOT NULL,
                PRIMARY KEY (ItemId, PropertyKey),
                FOREIGN KEY (ItemId) REFERENCES Item (Id) ON DELETE CASCADE
            )
            """);
    }
}
