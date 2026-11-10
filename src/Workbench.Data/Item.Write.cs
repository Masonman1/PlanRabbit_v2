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
        RequireColumns(connection, null, "Item", "Id", "AssemblyId", "TemplateId");
        RequireColumns(connection, null, "ItemBag", "ItemId", "PropertyKey", "Value");
        return connection;
    }

    private static void RequireColumns(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string table,
        params string[] columns)
    {
        if (!JobSqlite.TableExists(connection, transaction, table))
            throw new InvalidOperationException(table + " is missing.");

        foreach (var column in columns)
        {
            var present = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM pragma_table_info('" + table + "') WHERE name = '" + column + "'",
                transaction: transaction);
            if (present == 0)
                throw new InvalidOperationException(table + " is missing " + column + ".");
        }
    }
}
