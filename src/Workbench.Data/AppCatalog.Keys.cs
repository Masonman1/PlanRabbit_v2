using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppCatalog
{
    public IReadOnlyList<PropertyKey> LoadPropertyKeys()
    {
        using var connection = Open();
        var rows = connection.Query<PropertyKey>(
            "SELECT Key, Label, ValueType, Unit FROM PropertyKey ORDER BY Key");
        return rows.ToList();
    }

    public void SavePropertyKey(PropertyKey propertyKey)
    {
        using var connection = Open();
        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM PropertyKey WHERE Key = @Key",
            propertyKey);
        if (count == 0)
        {
            connection.Execute(
                """
                INSERT INTO PropertyKey (Key, Label, ValueType, Unit)
                VALUES (@Key, @Label, @ValueType, @Unit)
                """,
                propertyKey);
            return;
        }

        connection.Execute(
            """
            UPDATE PropertyKey
            SET Label = @Label, ValueType = @ValueType, Unit = @Unit
            WHERE Key = @Key
            """,
            propertyKey);
    }

    public IReadOnlyList<Definition> LoadDefinitions()
    {
        using var connection = Open();
        var rows = connection.Query<Definition>(
            "SELECT Key, Kind, Expression FROM Definition ORDER BY Key, Kind");
        return rows.ToList();
    }

    public void SaveDefinition(Definition definition)
    {
        if (!IsDefinitionKind(definition.Kind))
            throw new ArgumentException("Kind is linear, area, count, or all.");

        using var connection = Open();
        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM Definition WHERE Key = @Key AND Kind = @Kind",
            definition);
        if (count == 0)
        {
            connection.Execute(
                """
                INSERT INTO Definition (Key, Kind, Expression)
                VALUES (@Key, @Kind, @Expression)
                """,
                definition);
            return;
        }

        connection.Execute(
            """
            UPDATE Definition
            SET Expression = @Expression
            WHERE Key = @Key AND Kind = @Kind
            """,
            definition);
    }

    public Definition? LookupDefinition(string key, string kind)
    {
        using var connection = Open();
        return connection.QuerySingleOrDefault<Definition>(
            """
            SELECT Key, Kind, Expression
            FROM Definition
            WHERE Key = @Key AND Kind = @Kind
            """,
            new { Key = key, Kind = kind });
    }

    private static bool IsDefinitionKind(string kind)
    {
        return kind is "linear" or "area" or "count" or "all";
    }
}
