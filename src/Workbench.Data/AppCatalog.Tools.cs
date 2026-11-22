using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class AppCatalog
{
    public IReadOnlyDictionary<string, string> LoadBag(string toolId)
    {
        using var connection = Open();
        var rows = connection.Query<ToolBagRow>(
            """
            SELECT PropertyKey, Value
            FROM ToolBag
            WHERE ToolId = @ToolId
            ORDER BY PropertyKey
            """,
            new { ToolId = toolId });
        var values = new Dictionary<string, string>();
        foreach (var row in rows)
            values[row.PropertyKey] = row.Value;

        return values;
    }

    private const string BagClearKey = "linear-bag-clear";

    private static void ClearBagsOnce(SqliteConnection connection)
    {
        var done = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM Preference WHERE Key = @Key",
            new { Key = BagClearKey });
        if (done != 0)
            return;

        var stores = connection.Query<string>("SELECT Path FROM Store").ToList();
        GeometryStore.ClearGeometryBags(stores);
        using var transaction = connection.BeginTransaction();
        connection.Execute("DELETE FROM ToolBag", transaction: transaction);
        connection.Execute(
            """
            INSERT INTO Preference (Key, Value)
            VALUES (@Key, @Value)
            """,
            new { Key = BagClearKey, Value = "1" },
            transaction);
        transaction.Commit();
    }

    private sealed class ToolBagRow
    {
        public string PropertyKey { get; set; } = "";

        public string Value { get; set; } = "";
    }
}
