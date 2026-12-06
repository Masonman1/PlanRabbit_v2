using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppCatalog
{
    private const string FormulaSmokeToolId = "formula-smoke";

    private const string FormulaSmokeTabId = "formula-smoke";

    private const string FormulaSmokeTitle = "Formula Smoke";

    private static void EnsureFormulaSmoke(SqliteConnection connection)
    {
        var existing = connection.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM ToolTemplate
            WHERE Id = @Id
            """,
            new { Id = FormulaSmokeToolId });
        if (existing != 0)
            return;

        EnsureTemplateTabs(connection);
        using var transaction = connection.BeginTransaction();
        connection.Execute(
            """
            INSERT INTO ToolTemplate (Id, Kind, IsDefault, FormGridWidth, FormGridHeight)
            VALUES (@Id, @Kind, 0, '', '')
            """,
            new
            {
                Id = FormulaSmokeToolId,
                Kind = ToolTemplate.LinearKind
            },
            transaction);
        var order = 0;
        StoreSmokeRow(
            connection,
            transaction,
            new PropertyRecord
            {
                Label = ScaffoldName,
                Type = TypeText,
                Formula = FormulaSmokeTitle,
                OnForm = 1,
                OrderIndex = order
            });
        foreach (var row in SampleRows())
        {
            order++;
            row.OrderIndex = order;
            StoreSmokeRow(connection, transaction, row);
        }

        var sort = connection.ExecuteScalar<long>(
            """
            SELECT COALESCE(MAX(SortOrder), 0)
            FROM TemplateTab
            """,
            transaction: transaction);
        connection.Execute(
            """
            INSERT INTO TemplateTab (Id, Name, IsDefaults, SortOrder, Exclude)
            VALUES (@Id, @Name, 0, @SortOrder, 0)
            """,
            new
            {
                Id = FormulaSmokeTabId,
                Name = FormulaSmokeTitle,
                SortOrder = sort + 1
            },
            transaction);
        connection.Execute(
            """
            INSERT INTO TemplateTabItem (TabId, ToolId, FolderId, Name, ParentId, SortOrder)
            VALUES (@TabId, @ToolId, '', '', '', 0)
            """,
            new
            {
                TabId = FormulaSmokeTabId,
                ToolId = FormulaSmokeToolId
            },
            transaction);
        transaction.Commit();
    }

    private static void StoreSmokeRow(
        SqliteConnection connection,
        SqliteTransaction transaction,
        PropertyRecord row)
    {
        if (InsertToolBagRow(connection, transaction, FormulaSmokeToolId, row) != 1)
            throw new InvalidOperationException("Formula smoke row was not stored.");
    }

    private static PropertyRecord[] SampleRows()
    {
        return new[]
        {
            Sample("BaseNum", TypeNumber, "10"),
            Sample("BaseText", TypeText, "Alpha"),
            Sample("BaseDec", TypeNumber, "2.5"),
            Sample("NumLiteral", TypeNumber, "42"),
            Sample("NumNeg", TypeNumber, "-7"),
            Sample("NumDec", TypeNumber, "3.14"),
            Sample("NumAdd", TypeNumber, "10 + 5"),
            Sample("NumSub", TypeNumber, "10 - 3"),
            Sample("NumMul", TypeNumber, "4 * 5"),
            Sample("NumDiv", TypeNumber, "20 / 4"),
            Sample("NumPrec", TypeNumber, "2 + 3 * 4"),
            Sample("NumParen", TypeNumber, "(2 + 3) * 4"),
            Sample("NumNest", TypeNumber, "((2 + 3) * 4) - 1"),
            Sample("NumLookup", TypeNumber, "[BaseNum]"),
            Sample("NumMix", TypeNumber, "[BaseNum] + 5"),
            Sample("NumTwoLook", TypeNumber, "[BaseNum] * [BaseDec]"),
            Sample("NumPrim", TypeNumber, "!LinearTotal"),
            Sample("NumPrimMath", TypeNumber, "!LinearTotal + 10"),
            Sample("NumPrimCount", TypeNumber, "!PointCount + !SegmentCount"),
            Sample("NumDivZero", TypeNumber, "10 / 0"),
            Sample("NumUnknown", TypeNumber, "[Missing]"),
            Sample("NumTextLook", TypeNumber, "[BaseText]"),
            Sample("TextLiteral", TypeText, "Hello"),
            Sample("TextSpace", TypeText, "Hello World"),
            Sample("TextLook", TypeText, "[BaseText]"),
            Sample("TextBefore", TypeText, "Pre [BaseText]"),
            Sample("TextAfter", TypeText, "[BaseText] Post"),
            Sample("TextBoth", TypeText, "A [BaseText] Z"),
            Sample("TextTwo", TypeText, "[BaseText]-[BaseText]"),
            Sample("TextNumLook", TypeText, "[BaseNum]"),
            Sample("TextMixNum", TypeText, "Count: [BaseNum]"),
            Sample("TextEmpty", TypeText, ""),
            Sample("TextOnlyBrackets", TypeText, "[]"),
            Sample("TextUnknown", TypeText, "[Missing]")
        };
    }

    private static PropertyRecord Sample(string label, string type, string formula)
    {
        return new PropertyRecord
        {
            Label = label,
            Type = type,
            Formula = formula
        };
    }
}
