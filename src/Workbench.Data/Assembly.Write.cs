using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class Assembly
{
    private readonly string _databasePath;

    public Assembly(string databasePath)
    {
        _databasePath = databasePath;
    }

    public void Write(string id, string instanceId, IReadOnlyDictionary<string, string>? bag)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(instanceId))
            return;

        if (bag is null)
            throw new ArgumentNullException(nameof(bag));

        using var connection = Open();
        using var transaction = connection.BeginTransaction();

        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM Assembly WHERE Id = @Id",
            new { Id = id },
            transaction);
        if (count == 0)
        {
            connection.Execute(
                """
                INSERT INTO Assembly (Id, InstanceId)
                VALUES (@Id, @InstanceId)
                """,
                new { Id = id, InstanceId = instanceId },
                transaction);
        }

        var bagCount = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM AssemblyBag WHERE AssemblyId = @Id",
            new { Id = id },
            transaction);
        if (bagCount == 0)
        {
            foreach (var entry in bag)
            {
                if (string.IsNullOrEmpty(entry.Key) || entry.Value is null)
                    continue;

                connection.Execute(
                    """
                    INSERT INTO AssemblyBag (AssemblyId, PropertyKey, Value)
                    VALUES (@AssemblyId, @PropertyKey, @Value)
                    """,
                    new
                    {
                        AssemblyId = id,
                        PropertyKey = entry.Key,
                        Value = entry.Value
                    },
                    transaction);
            }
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
        RequireColumns(connection, null, "Assembly", "Id", "InstanceId");
        RequireColumns(connection, null, "AssemblyBag", "AssemblyId", "PropertyKey", "Value");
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
