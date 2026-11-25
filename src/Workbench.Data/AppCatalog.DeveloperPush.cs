using System.Data.Common;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class AppCatalog
{
    private static readonly object ToolCascadeGate = new();

    private void QueueToolCascade(bool renamed, string previous, string group, string label)
    {
        ThreadPool.QueueUserWorkItem(_ =>
        {
            lock (ToolCascadeGate)
            {
                try
                {
                    using var connection = OpenToolCascade();
                    using var transaction = connection.BeginTransaction();
                    if (renamed)
                        PushDefaultRename(connection, transaction, previous, group, label);
                    else
                        PushDefaultLabel(connection, transaction, group, label);

                    transaction.Commit();
                }
                catch (Exception error) when (error is InvalidOperationException
                    or IOException
                    or ArgumentException
                    or DbException
                    or OverflowException)
                {
                }
            }
        });
    }

    private SqliteConnection OpenToolCascade()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 1
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private void PushDefaultAdd(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string group,
        string label)
    {
        var types = TypesForGroup(group);
        if (types.Count == 0)
            return;

        var row = ReadDefaultRow(connection, transaction, group, label);
        if (row is null)
            return;

        InsertToolLabel(connection, transaction, types, row);
    }

    private static void PushDefaultLabel(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string group,
        string label)
    {
        var row = ReadDefaultRow(connection, transaction, group, label);
        if (row is null)
            return;

        WriteToolLabel(connection, transaction, row);
    }

    private void PushDefaultRename(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string previous,
        string group,
        string label)
    {
        if (string.Equals(previous, label, StringComparison.Ordinal))
        {
            PushDefaultLabel(connection, transaction, group, label);
            return;
        }

        var row = ReadDefaultRow(connection, transaction, group, label);
        if (row is null)
            return;

        WriteToolRename(connection, transaction, previous, row);
    }

    private void PushDefaultDelete(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string label)
    {
        if (string.IsNullOrEmpty(label))
            return;

        DeleteToolLabel(connection, transaction, label);
    }

    private static DefaultRow? ReadDefaultRow(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string group,
        string label)
    {
        return connection.QuerySingleOrDefault<DefaultRow>(
            """
            SELECT Label, AdvancedGroup, ValueType, Unit, Formula, Input,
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
                    InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup)
                VALUES (
                    @ToolId, @Label, @ValueType, @Unit, @Formula, @Input,
                    @InputCondition, @Units, @OrderIndex, @FormPlacement, @Locked, @AdvancedGroup)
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
                    Locked = row.Locked,
                    AdvancedGroup = row.AdvancedGroup ?? ""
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
                Locked = @Locked,
                AdvancedGroup = @AdvancedGroup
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
                Locked = row.Locked,
                AdvancedGroup = row.AdvancedGroup ?? ""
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
                Locked = @Locked,
                AdvancedGroup = @AdvancedGroup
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
                Locked = row.Locked,
                AdvancedGroup = row.AdvancedGroup ?? ""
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

    private sealed class ToolKind
    {
        public string? Id { get; set; }

        public string? Kind { get; set; }
    }

    private sealed class DefaultRow
    {
        public string? Label { get; set; }

        public string? AdvancedGroup { get; set; }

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
