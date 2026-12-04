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
        var grid = connection.QuerySingleOrDefault<FormGrid>(
            """
            SELECT FormGridWidth AS Width, FormGridHeight AS Height
            FROM ToolTemplate
            WHERE Id = @Id
            """,
            new { Id = ToolTemplate.LinearDefaultId },
            transaction);
        connection.Execute(
            """
            INSERT INTO ToolTemplate (Id, Kind, Name, SourceId, IsDefault, FormGridWidth, FormGridHeight)
            VALUES (@Id, @Kind, @Name, @SourceId, @IsDefault, @FormGridWidth, @FormGridHeight)
            """,
            new
            {
                copy.Id,
                copy.Kind,
                copy.Name,
                copy.SourceId,
                copy.IsDefault,
                FormGridWidth = grid?.Width ?? "",
                FormGridHeight = grid?.Height ?? ""
            },
            transaction);
        CopyDefaultBag(connection, transaction, copy.Id);
        transaction.Commit();
        return copy;
    }
}
