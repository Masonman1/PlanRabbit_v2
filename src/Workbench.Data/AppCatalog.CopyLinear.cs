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

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var copy = new ToolTemplate
        {
            Id = Guid.NewGuid().ToString("N"),
            Kind = ToolTemplate.LinearKind,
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
            INSERT INTO ToolTemplate (Id, Kind, IsDefault, FormGridWidth, FormGridHeight)
            VALUES (@Id, @Kind, @IsDefault, @FormGridWidth, @FormGridHeight)
            """,
            new
            {
                copy.Id,
                copy.Kind,
                copy.IsDefault,
                FormGridWidth = grid?.Width ?? "",
                FormGridHeight = grid?.Height ?? ""
            },
            transaction);
        CopyDefaultBag(connection, transaction, copy.Id);
        if (typed.Length > 0)
        {
            connection.Execute(
                """
                UPDATE ToolBag
                SET Formula = @Formula
                WHERE ToolId = @ToolId AND Label = @Label
                """,
                new
                {
                    Formula = typed,
                    ToolId = copy.Id,
                    Label = ScaffoldName
                },
                transaction);
        }

        transaction.Commit();
        return copy;
    }
}
