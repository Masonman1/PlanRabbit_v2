using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class AppCatalog
{
    private void PushDefaultAdd(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string group,
        string label)
    {
        if (!DeveloperModeOn(connection, transaction))
            return;

        var types = TypesForGroup(group);
        if (types.Count == 0)
            return;

        var row = ReadDefaultRow(connection, transaction, group, label);
        if (row is null)
            return;

        InsertToolLabel(connection, transaction, types, row);
        EachJob(
            connection,
            transaction,
            store => store.InsertBagForTypes(types, row.Label ?? "", row.Formula ?? ""));
    }

    private void PushDefaultLabel(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string group,
        string label)
    {
        if (!DeveloperModeOn(connection, transaction))
            return;

        var row = ReadDefaultRow(connection, transaction, group, label);
        if (row is null)
            return;

        WriteToolLabel(connection, transaction, row);
        EachJob(connection, transaction, store => store.UpdateBagLabel(row.Label ?? "", row.Formula ?? ""));
    }

    private void PushDefaultRename(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string previous,
        string group,
        string label)
    {
        if (!DeveloperModeOn(connection, transaction))
            return;

        if (string.Equals(previous, label, StringComparison.Ordinal))
        {
            PushDefaultLabel(connection, transaction, group, label);
            return;
        }

        var row = ReadDefaultRow(connection, transaction, group, label);
        if (row is null)
            return;

        WriteToolRename(connection, transaction, previous, row);
        EachJob(connection, transaction, store => store.RenameBagLabel(previous, row.Label ?? "", row.Formula ?? ""));
    }

    private void PushDefaultDelete(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string label)
    {
        if (!DeveloperModeOn(connection, transaction) || string.IsNullOrEmpty(label))
            return;

        DeleteToolLabel(connection, transaction, label);
        EachJob(connection, transaction, store => store.DeleteBagLabel(label));
    }

    private static bool DeveloperModeOn(SqliteConnection connection, SqliteTransaction transaction)
    {
        var value = connection.ExecuteScalar<string>(
            "SELECT Value FROM Preference WHERE Key = @Key",
            new { Key = AppPreference.DeveloperModeKey },
            transaction);
        return value == "1";
    }

    private static DefaultRow? ReadDefaultRow(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string group,
        string label)
    {
        return connection.QuerySingleOrDefault<DefaultRow>(
            """
            SELECT Label, ValueType, Unit, Formula, Input,
                   InputCondition, Units, OrderIndex, FormPlacement, Locked
            FROM DefaultProperty
            WHERE "Group" = @Group AND Label = @Label
            """,
            new { Group = group, Label = label },
            transaction);
    }

    private static void InsertToolLabel(
        SqliteConnection connection,
        SqliteTransaction transaction,
        IReadOnlyList<string> types,
        DefaultRow row)
    {
        var accepted = new HashSet<string>(types, StringComparer.Ordinal);
        var tools = connection.Query<ToolKind>(
            """
            SELECT Id, Kind
            FROM ToolTemplate
            WHERE IsDefault = 0
            """,
            transaction: transaction);
        foreach (var tool in tools)
        {
            if (string.IsNullOrEmpty(tool.Id))
                continue;

            if (!accepted.Contains(CanonicalType(tool.Kind)))
                continue;

            connection.Execute(
                """
                INSERT INTO ToolBag (
                    ToolId, Label, ValueType, Unit, Formula, Input,
                    InputCondition, Units, OrderIndex, FormPlacement, Locked)
                VALUES (
                    @ToolId, @Label, @ValueType, @Unit, @Formula, @Input,
                    @InputCondition, @Units, @OrderIndex, @FormPlacement, @Locked)
                ON CONFLICT(ToolId, Label) DO NOTHING
                """,
                new
                {
                    ToolId = tool.Id,
                    Label = row.Label ?? "",
                    ValueType = row.ValueType ?? "",
                    Unit = row.Unit ?? "",
                    Formula = row.Formula ?? "",
                    Input = row.Input,
                    InputCondition = row.InputCondition ?? "",
                    Units = row.Units ?? "",
                    OrderIndex = row.OrderIndex,
                    FormPlacement = row.FormPlacement ?? "",
                    Locked = row.Locked
                },
                transaction);
        }
    }

    private static void WriteToolLabel(
        SqliteConnection connection,
        SqliteTransaction transaction,
        DefaultRow row)
    {
        connection.Execute(
            """
            UPDATE ToolBag
            SET ValueType = @ValueType,
                Unit = @Unit,
                Formula = @Formula,
                Input = @Input,
                InputCondition = @InputCondition,
                Units = @Units,
                OrderIndex = @OrderIndex,
                FormPlacement = @FormPlacement,
                Locked = @Locked
            WHERE Label = @Label
            """,
            new
            {
                Label = row.Label ?? "",
                ValueType = row.ValueType ?? "",
                Unit = row.Unit ?? "",
                Formula = row.Formula ?? "",
                Input = row.Input,
                InputCondition = row.InputCondition ?? "",
                Units = row.Units ?? "",
                OrderIndex = row.OrderIndex,
                FormPlacement = row.FormPlacement ?? "",
                Locked = row.Locked
            },
            transaction);
    }

    private static void WriteToolRename(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string previous,
        DefaultRow row)
    {
        var label = row.Label ?? "";
        var tools = connection.Query<string>(
            "SELECT ToolId FROM ToolBag WHERE Label = @Previous",
            new { Previous = previous },
            transaction).ToList();
        foreach (var toolId in tools)
        {
            connection.Execute(
                """
                DELETE FROM ToolBag
                WHERE ToolId = @ToolId AND Label = @Label
                """,
                new { ToolId = toolId, Label = label },
                transaction);
        }

        connection.Execute(
            """
            UPDATE ToolBag
            SET Label = @Label,
                ValueType = @ValueType,
                Unit = @Unit,
                Formula = @Formula,
                Input = @Input,
                InputCondition = @InputCondition,
                Units = @Units,
                OrderIndex = @OrderIndex,
                FormPlacement = @FormPlacement,
                Locked = @Locked
            WHERE Label = @Previous
            """,
            new
            {
                Previous = previous,
                Label = label,
                ValueType = row.ValueType ?? "",
                Unit = row.Unit ?? "",
                Formula = row.Formula ?? "",
                Input = row.Input,
                InputCondition = row.InputCondition ?? "",
                Units = row.Units ?? "",
                OrderIndex = row.OrderIndex,
                FormPlacement = row.FormPlacement ?? "",
                Locked = row.Locked
            },
            transaction);
    }

    private static void DeleteToolLabel(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string label)
    {
        connection.Execute(
            "DELETE FROM ToolBag WHERE Label = @Label",
            new { Label = label },
            transaction);
    }

    private static void EachJob(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Action<GeometryStore> apply)
    {
        var stores = connection.Query<string>(
            "SELECT Path FROM Store ORDER BY SortOrder, Path",
            transaction: transaction);
        foreach (var store in stores)
        {
            if (string.IsNullOrWhiteSpace(store) || !Directory.Exists(store))
                continue;

            foreach (var jobPath in Directory.EnumerateDirectories(store))
            {
                if (!JobStore.CanOpen(jobPath))
                    continue;

                apply(new GeometryStore(Path.Combine(jobPath, "project.sqlite")));
            }
        }
    }

    private sealed class ToolKind
    {
        public string? Id { get; set; }

        public string? Kind { get; set; }
    }

    private sealed class DefaultRow
    {
        public string? Label { get; set; }

        public string? ValueType { get; set; }

        public string? Unit { get; set; }

        public string? Formula { get; set; }

        public long Input { get; set; }

        public string? InputCondition { get; set; }

        public string? Units { get; set; }

        public long OrderIndex { get; set; }

        public string? FormPlacement { get; set; }

        public long Locked { get; set; }
    }
}
