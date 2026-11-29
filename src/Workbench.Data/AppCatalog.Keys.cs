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
}
