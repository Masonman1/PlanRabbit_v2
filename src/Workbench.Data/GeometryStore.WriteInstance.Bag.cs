using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public sealed class PropertyDraft
{
    public string Origin { get; init; } = "";

    public PropertyRecord Row { get; init; } = new();
}

public partial class GeometryStore
{
    public IReadOnlyList<PropertyRecord> ReadInstanceProperties(string instanceId)
    {
        var records = new List<PropertyRecord>();
        if (string.IsNullOrEmpty(instanceId))
            return records;

        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometryBag"))
            return records;

        var rows = connection.Query<BagStored>(
            """
            SELECT Label,
                   Formula,
                   InputUnits,
                   Units,
                   Locked,
                   Input,
                   AdvancedGroup,
                   OrderIndex
            FROM GeometryBag
            WHERE InstanceId = @InstanceId
            ORDER BY OrderIndex, Label
            """,
            new { InstanceId = instanceId });
        foreach (var row in rows)
            records.Add(MapBag(row));

        return records;
    }

    public void SaveInstanceRows(string instanceId, IReadOnlyList<PropertyDraft> rows)
    {
        if (string.IsNullOrEmpty(instanceId))
            throw new InvalidOperationException("Job is not open.");

        if (rows is null)
            throw new ArgumentNullException(nameof(rows));

        using var connection = Open();
        RequireSchema(connection);
        using var transaction = connection.BeginTransaction();
        foreach (var draft in rows)
        {
            if (draft?.Row is null)
            {
                transaction.Rollback();
                throw new InvalidOperationException("The value was not saved.");
            }

            var origin = string.IsNullOrEmpty(draft.Origin) ? (draft.Row.Label ?? "") : draft.Origin;
            var label = (draft.Row.Label ?? "").Trim();
            if (origin.Length == 0 || label.Length == 0 || origin.StartsWith("!", StringComparison.Ordinal))
                continue;

            var count = connection.Execute(
                """
                UPDATE GeometryBag
                SET Label = @Label,
                    Formula = @Formula,
                    InputUnits = @InputUnits,
                    Units = @Units,
                    Locked = @Locked,
                    Input = @Input,
                    AdvancedGroup = @AdvancedGroup,
                    OrderIndex = @OrderIndex
                WHERE InstanceId = @InstanceId AND Label = @Origin
                """,
                new
                {
                    Label = label,
                    Formula = draft.Row.Formula ?? "",
                    InputUnits = draft.Row.InputUnits ?? "",
                    Units = draft.Row.Units ?? "",
                    Locked = draft.Row.Locked ? 1 : 0,
                    Input = draft.Row.Input,
                    AdvancedGroup = draft.Row.AdvancedGroup ?? "",
                    OrderIndex = draft.Row.OrderIndex,
                    InstanceId = instanceId,
                    Origin = origin
                },
                transaction);
            if (count != 1)
            {
                transaction.Rollback();
                throw new InvalidOperationException("The value was not saved.");
            }
        }

        transaction.Commit();
    }

    public PropertyRecord? ReadInstanceProperty(string instanceId, string label)
    {
        if (string.IsNullOrEmpty(instanceId) || string.IsNullOrEmpty(label))
            return null;

        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometryBag"))
            return null;

        var row = connection.QuerySingleOrDefault<BagStored>(
            """
            SELECT Label,
                   Formula,
                   InputUnits,
                   Units,
                   Locked,
                   Input,
                   AdvancedGroup,
                   OrderIndex
            FROM GeometryBag
            WHERE InstanceId = @InstanceId AND Label = @Label
            """,
            new { InstanceId = instanceId, Label = label });
        return row is null ? null : MapBag(row);
    }

    public string ReadBagValue(string instanceId, string key)
    {
        return ReadInstanceProperty(instanceId, key)?.Formula ?? "";
    }

    public void WriteInstanceBag(string instanceId, IReadOnlyDictionary<string, string> values)
    {
        if (string.IsNullOrEmpty(instanceId) || values is null)
            return;

        using var connection = Open();
        RequireSchema(connection);
        using var transaction = connection.BeginTransaction();
        foreach (var entry in values)
        {
            if (string.IsNullOrEmpty(entry.Key) || entry.Key.StartsWith("!", StringComparison.Ordinal))
                continue;

            UpsertBagRow(connection, transaction, instanceId, entry.Key, entry.Value ?? "");
        }

        transaction.Commit();
    }

    private static void UpsertBagRow(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string instanceId,
        string key,
        string value)
    {
        connection.Execute(
            """
            INSERT INTO GeometryBag (
                InstanceId, Label, Formula, InputUnits, Units, Locked, Input, AdvancedGroup, Result)
            VALUES (@InstanceId, @Label, @Formula, '', '', 0, 0, '', '')
            ON CONFLICT(InstanceId, Label) DO UPDATE SET Formula = excluded.Formula
            """,
            new
            {
                InstanceId = instanceId,
                Label = key,
                Formula = value ?? ""
            },
            transaction);
    }

    private static PropertyRecord MapBag(BagStored row)
    {
        return new PropertyRecord
        {
            Label = row.Label ?? "",
            Formula = row.Formula ?? "",
            InputUnits = row.InputUnits ?? "",
            Units = row.Units ?? "",
            Locked = row.Locked != 0,
            Input = PropertyRecord.Clamp(row.Input),
            AdvancedGroup = row.AdvancedGroup ?? "",
            OrderIndex = PropertyRecord.Clamp(row.OrderIndex)
        };
    }

    private sealed class BagStored
    {
        public string? Label { get; set; }

        public string? Formula { get; set; }

        public string? InputUnits { get; set; }

        public string? Units { get; set; }

        public long Locked { get; set; }

        public long Input { get; set; }

        public string? AdvancedGroup { get; set; }

        public long OrderIndex { get; set; }
    }
}
