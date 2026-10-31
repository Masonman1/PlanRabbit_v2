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
        Ensure(connection);
        return connection;
    }

    private static void Ensure(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS Assembly (
                Id TEXT NOT NULL PRIMARY KEY,
                InstanceId TEXT NOT NULL,
                FOREIGN KEY (InstanceId) REFERENCES GeometryInstance (Id) ON DELETE CASCADE
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS AssemblyBag (
                AssemblyId TEXT NOT NULL,
                PropertyKey TEXT NOT NULL,
                Value TEXT NOT NULL,
                PRIMARY KEY (AssemblyId, PropertyKey),
                FOREIGN KEY (AssemblyId) REFERENCES Assembly (Id) ON DELETE CASCADE
            )
            """);
    }
}
