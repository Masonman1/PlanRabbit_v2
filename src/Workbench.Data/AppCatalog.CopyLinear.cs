using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppCatalog
{
    public ToolTemplate CopyLinear(IReadOnlyDictionary<string, string> values)
    {
        if (values is null)
            throw new ArgumentNullException(nameof(values));

        values.TryGetValue(ScaffoldName, out var entered);
        var typed = (entered ?? "").Trim();
        var name = typed.Length == 0 ? ToolTemplate.LinearName : typed;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var copy = new ToolTemplate
        {
            Id = Guid.NewGuid().ToString("N"),
            Kind = ToolTemplate.LinearKind,
            Name = name,
            SourceId = ToolTemplate.LinearDefaultId,
            IsDefault = 0
        };
        connection.Execute(
            """
            INSERT INTO ToolTemplate (Id, Kind, Name, SourceId, IsDefault)
            VALUES (@Id, @Kind, @Name, @SourceId, @IsDefault)
            """,
            copy,
            transaction);
        CopyDefaultBag(connection, transaction, copy.Id);
        transaction.Commit();
        return copy;
    }
}
