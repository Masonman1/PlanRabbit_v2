using Dapper;

namespace Workbench.Data;

public partial class GeometryStore
{
    public int WriteFormulaResults(
        string instanceId,
        string label,
        string formula,
        IReadOnlyDictionary<string, string> results)
    {
        if (string.IsNullOrEmpty(instanceId) || string.IsNullOrEmpty(label))
            return 0;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var written = connection.Execute(
            """
            UPDATE GeometryBag
            SET Formula = @Formula
            WHERE InstanceId = @InstanceId AND Label = @Label
            """,
            new
            {
                Formula = formula ?? "",
                InstanceId = instanceId,
                Label = label
            },
            transaction);
        if (written == 0)
        {
            transaction.Rollback();
            return 0;
        }

        if (results is not null)
        {
            foreach (var entry in results)
            {
                if (string.IsNullOrEmpty(entry.Key) || SystemPrimitive(entry.Key))
                    continue;

                connection.Execute(
                    """
                    UPDATE GeometryBag
                    SET Result = @Result
                    WHERE InstanceId = @InstanceId AND Label = @Label
                    """,
                    new
                    {
                        Result = entry.Value ?? "",
                        InstanceId = instanceId,
                        Label = entry.Key
                    },
                    transaction);
            }
        }

        transaction.Commit();
        return written;
    }

    private static readonly string[] SystemPrimitives =
    {
        "!LinearTotal",
        "!PointCount",
        "!SegmentCount"
    };

    private static bool SystemPrimitive(string label)
    {
        foreach (var name in SystemPrimitives)
        {
            if (string.Equals(name, label, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
