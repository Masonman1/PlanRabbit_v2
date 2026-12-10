using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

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

        PropertyNameColumn.UseName(connection, null, "GeometryBag");
        EnsureBagDecimalPlaces(connection, null);
        EnsureBagType(connection, null);
        var rows = connection.Query<BagStored>(
            """
            SELECT Name,
                   Formula,
                   InputUnits,
                   Units,
                   Locked,
                   Input,
                   AdvancedGroup,
                   OrderIndex,
                   DecimalPlaces,
                   Type
            FROM GeometryBag
            WHERE InstanceId = @InstanceId
            ORDER BY OrderIndex, Name
            """,
            new { InstanceId = instanceId });
        foreach (var row in rows)
            records.Add(MapBag(row));

        return records;
    }

    public PropertyRecord? ReadInstanceProperty(string instanceId, string label)
    {
        if (string.IsNullOrEmpty(instanceId) || string.IsNullOrEmpty(label))
            return null;

        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometryBag"))
            return null;

        PropertyNameColumn.UseName(connection, null, "GeometryBag");
        EnsureBagDecimalPlaces(connection, null);
        EnsureBagType(connection, null);
        var row = connection.QuerySingleOrDefault<BagStored>(
            """
            SELECT Name,
                   Formula,
                   InputUnits,
                   Units,
                   Locked,
                   Input,
                   AdvancedGroup,
                   OrderIndex,
                   DecimalPlaces,
                   Type
            FROM GeometryBag
            WHERE InstanceId = @InstanceId AND Name = @Name
            """,
            new { InstanceId = instanceId, Name = label });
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
            if (string.IsNullOrEmpty(entry.Key) || GeometryPrimitive.Is(entry.Key))
                continue;

            var type = string.Equals(entry.Key, AppCatalog.ScaffoldName, StringComparison.Ordinal)
                ? AppCatalog.TypeText
                : AppCatalog.TypeNumber;
            UpsertBagRow(connection, transaction, instanceId, entry.Key, entry.Value ?? "", type);
        }

        transaction.Commit();
    }

    private static void UpsertBagRow(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string instanceId,
        string key,
        string value,
        string type)
    {
        connection.Execute(
            """
            INSERT INTO GeometryBag (
                InstanceId, Name, Formula, InputUnits, Units, Locked, Input, AdvancedGroup, Result, Type)
            VALUES (@InstanceId, @Name, @Formula, '', '', 0, 0, '', '', @Type)
            ON CONFLICT(InstanceId, Name) DO UPDATE SET Formula = excluded.Formula
            """,
            new
            {
                InstanceId = instanceId,
                Name = key,
                Formula = value ?? "",
                Type = type ?? ""
            },
            transaction);
    }

    private static PropertyRecord MapBag(BagStored row)
    {
        return new PropertyRecord
        {
            Name = row.Name ?? "",
            Formula = row.Formula ?? "",
            InputUnits = row.InputUnits ?? "",
            Units = row.Units ?? "",
            Locked = row.Locked != 0,
            Input = PropertyRecord.Clamp(row.Input),
            AdvancedGroup = row.AdvancedGroup ?? "",
            OrderIndex = PropertyRecord.Clamp(row.OrderIndex),
            DecimalPlaces = PropertyRecord.Clamp(row.DecimalPlaces),
            Type = row.Type ?? ""
        };
    }

    private sealed class BagStored
    {
        public string? Name { get; set; }

        public string? Formula { get; set; }

        public string? InputUnits { get; set; }

        public string? Units { get; set; }

        public long Locked { get; set; }

        public long Input { get; set; }

        public string? AdvancedGroup { get; set; }

        public long OrderIndex { get; set; }

        public long DecimalPlaces { get; set; }

        public string? Type { get; set; }
    }
}
