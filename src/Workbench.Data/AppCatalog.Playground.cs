using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public sealed class PlaygroundRow
{
    public long Id { get; set; }

    public string Name { get; set; } = "";

    public string Value { get; set; } = "";

    public long Number { get; set; }
}

public partial class AppCatalog
{
    public IReadOnlyList<PlaygroundRow> ReadPlayground()
    {
        using var connection = Open();
        EnsurePlayground(connection);
        return connection.Query<PlaygroundRow>(
            """
            SELECT Id,
                   IFNULL(Name, '') AS Name,
                   IFNULL(Value, '') AS Value,
                   IFNULL(Number, 0) AS Number
            FROM Playground
            ORDER BY Id
            """).ToList();
    }

    public void WritePlayground(PlaygroundRow row, string column)
    {
        if (row is null)
            throw new ArgumentNullException(nameof(row));

        using var connection = Open();
        EnsurePlayground(connection);
        switch (column)
        {
            case "Name":
                connection.Execute(
                    "UPDATE Playground SET Name = @Name WHERE Id = @Id",
                    row);
                return;
            case "Value":
                connection.Execute(
                    "UPDATE Playground SET Value = @Value WHERE Id = @Id",
                    row);
                return;
            case "Number":
                connection.Execute(
                    "UPDATE Playground SET Number = @Number WHERE Id = @Id",
                    row);
                return;
        }
    }

    private static void EnsurePlayground(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS Playground (
                Id INTEGER PRIMARY KEY,
                Name TEXT,
                Value TEXT,
                Number INTEGER
            )
            """);
        using var transaction = connection.BeginTransaction();
        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM Playground",
            transaction: transaction);
        if (count == 0)
        {
            connection.Execute(
                """
                INSERT INTO Playground (Name, Value, Number)
                VALUES ('Sample 1', 'Alpha', 1),
                       ('Sample 2', 'Beta', 2),
                       ('Sample 3', 'Gamma', 3)
                """,
                transaction: transaction);
        }

        transaction.Commit();
    }
}
