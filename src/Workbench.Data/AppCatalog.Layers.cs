using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class AppCatalog
{
    private static void EnsureLayers(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS PropertyLayer (
                Name TEXT NOT NULL PRIMARY KEY,
                SortOrder INTEGER NOT NULL,
                Locked INTEGER NOT NULL
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS LayerProperty (
                Layer TEXT NOT NULL,
                PropertyKey TEXT NOT NULL,
                ValueType TEXT NOT NULL,
                "Group" TEXT NOT NULL,
                Formula TEXT NOT NULL,
                Input INTEGER NOT NULL,
                InputCondition TEXT NOT NULL,
                Units TEXT NOT NULL,
                OrderIndex INTEGER NOT NULL,
                Locked INTEGER NOT NULL,
                FormPlacement TEXT NOT NULL,
                PRIMARY KEY (Layer, PropertyKey),
                FOREIGN KEY (Layer) REFERENCES PropertyLayer (Name)
            )
            """);
        using var transaction = connection.BeginTransaction();
        foreach (var layer in new[]
        {
            new { Name = "Base", SortOrder = 0 },
            new { Name = "Takeoff", SortOrder = 1 },
            new { Name = "Linear", SortOrder = 2 },
            new { Name = "Area", SortOrder = 3 },
            new { Name = "Count", SortOrder = 4 },
            new { Name = "Assembly", SortOrder = 5 },
            new { Name = "Item", SortOrder = 6 },
            new { Name = "Job", SortOrder = 7 }
        })
        {
            connection.Execute(
                """
                INSERT INTO PropertyLayer (Name, SortOrder, Locked)
                SELECT @Name, @SortOrder, 1
                WHERE NOT EXISTS (
                    SELECT 1 FROM PropertyLayer WHERE Name = @Name
                )
                """,
                layer,
                transaction);
        }

        transaction.Commit();
    }
}
