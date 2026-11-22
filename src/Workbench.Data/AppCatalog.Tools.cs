using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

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

    public void UpdateBags()
    {
        using var connection = Open();
        var rows = LinearRows(connection);
        var tools = connection.Query<string>(
            """
            SELECT Id
            FROM ToolTemplate
            WHERE Kind = @Kind
            """,
            new { Kind = ToolTemplate.LinearKind }).ToList();
        var stores = connection.Query<string>("SELECT Path FROM Store").ToList();
        using var transaction = connection.BeginTransaction();
        connection.Execute("DELETE FROM ToolBag", transaction: transaction);
        foreach (var toolId in tools)
        {
            if (string.IsNullOrEmpty(toolId))
                continue;

            foreach (var row in rows)
            {
                connection.Execute(
                    """
                    INSERT INTO ToolBag (ToolId, PropertyKey, Value)
                    VALUES (@ToolId, @PropertyKey, @Value)
                    """,
                    new
                    {
                        ToolId = toolId,
                        PropertyKey = row.Key,
                        Value = row.Value
                    },
                    transaction);
            }
        }

        transaction.Commit();
        GeometryStore.ReplaceLinearBags(stores, tools, rows);
    }

    private static List<(string Key, string Value)> LinearRows(SqliteConnection connection)
    {
        var rows = new List<(string Key, string Value)>();
        foreach (var layer in new[] { "Base", "Takeoff", "Linear" })
        {
            foreach (var record in ReadStored(connection, layer))
                rows.Add((record.Label, record.Formula));
        }

        return rows;
    }

    private sealed class ToolBagRow
    {
        public string PropertyKey { get; set; } = "";

        public string Value { get; set; } = "";
    }
}
