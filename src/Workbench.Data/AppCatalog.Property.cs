using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public sealed class PropertyRecord
{
    public string Key { get; set; } = "";

    public string Label { get; set; } = "";

    public string Layer { get; set; } = "";

    public string ValueType { get; set; } = "";

    public string Formula { get; set; } = "";

    public int Input { get; set; }

    public string InputCondition { get; set; } = "";

    public string Units { get; set; } = "";

    public int OrderIndex { get; set; }

    public string FormPlacement { get; set; } = "";

    public bool Locked { get; set; }
}

public partial class AppCatalog
{
    private static void EnsureProperty(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS Property (
                Key TEXT NOT NULL PRIMARY KEY,
                Label TEXT NOT NULL UNIQUE,
                Layer TEXT NOT NULL,
                ValueType TEXT NOT NULL,
                Unit TEXT NOT NULL,
                Formula TEXT NOT NULL,
                Input INTEGER NOT NULL,
                InputCondition TEXT NOT NULL,
                Units TEXT NOT NULL,
                OrderIndex INTEGER NOT NULL,
                FormPlacement TEXT NOT NULL,
                Locked INTEGER NOT NULL
            )
            """);
    }

    public IReadOnlyList<string> ReadPropertyLayers()
    {
        using var connection = Open();
        return connection.Query<string>(
            """
            SELECT Layer
            FROM Property
            GROUP BY Layer
            ORDER BY Layer
            """).ToList();
    }

    public IReadOnlyList<PropertyRecord> ReadProperties()
    {
        using var connection = Open();
        return ReadStored(connection, null);
    }

    public IReadOnlyList<PropertyRecord> ReadPropertyRows(string layer)
    {
        var name = layer ?? "";
        if (name.Length == 0)
            return Array.Empty<PropertyRecord>();

        using var connection = Open();
        return ReadStored(connection, name);
    }

    private static readonly string[] LinearLayers = { "Base", "Takeoff", "Linear" };

    public IReadOnlyList<PropertyRecord> ReadLinearProperties()
    {
        using var connection = Open();
        var records = new List<PropertyRecord>();
        foreach (var layer in LinearLayers)
        {
            foreach (var row in ReadStored(connection, layer))
                records.Add(row);
        }

        return records;
    }

    private static List<PropertyRecord> ReadStored(SqliteConnection connection, string? layer)
    {
        var rows = layer is null
            ? connection.Query<PropertyStored>(
                """
                SELECT Key,
                       Label,
                       Layer,
                       ValueType,
                       Formula,
                       Input,
                       InputCondition,
                       Units,
                       OrderIndex,
                       FormPlacement,
                       Locked
                FROM Property
                ORDER BY OrderIndex, Label
                """)
            : connection.Query<PropertyStored>(
                """
                SELECT Key,
                       Label,
                       Layer,
                       ValueType,
                       Formula,
                       Input,
                       InputCondition,
                       Units,
                       OrderIndex,
                       FormPlacement,
                       Locked
                FROM Property
                WHERE Layer = @Layer
                ORDER BY OrderIndex, Label
                """,
                new { Layer = layer });
        var records = new List<PropertyRecord>();
        foreach (var row in rows)
            records.Add(MapProperty(row));

        return records;
    }

    public string? AddPropertyRow(string layer, string? label = null)
    {
        var name = layer ?? "";
        if (name.Length == 0)
            return null;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var labels = connection.Query<string>(
            "SELECT Label FROM Property",
            transaction: transaction).ToHashSet(StringComparer.Ordinal);
        string stored;
        if (label is null)
        {
            stored = NextLabel(labels);
        }
        else
        {
            stored = label.Trim();
            if (stored.Length == 0 || labels.Contains(stored))
            {
                transaction.Commit();
                return null;
            }
        }

        var key = Guid.NewGuid().ToString();
        var inserted = connection.Execute(
            """
            INSERT INTO Property (
                Key, Label, Layer, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked)
            VALUES (@Key, @Label, @Layer, '', '', '', 0, '', '', 0, '', 0)
            """,
            new { Key = key, Label = stored, Layer = name },
            transaction);
        transaction.Commit();
        return inserted == 1 ? key : null;
    }

    public bool WritePropertyRow(string key, PropertyRecord row)
    {
        if (row is null)
            return false;

        var current = key ?? "";
        var label = row.Label ?? "";
        if (current.Length == 0)
            return false;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var stored = connection.QuerySingleOrDefault<PropertyLock>(
            """
            SELECT Label, Locked
            FROM Property
            WHERE Key = @Key
            """,
            new { Key = current },
            transaction);
        if (stored is null)
        {
            transaction.Commit();
            return false;
        }

        var renamed = !string.Equals(stored.Label ?? "", label, StringComparison.Ordinal);
        if (renamed)
        {
            if (stored.Locked != 0)
            {
                transaction.Commit();
                return false;
            }

            var taken = connection.ExecuteScalar<long>(
                """
                SELECT COUNT(*)
                FROM Property
                WHERE Label = @Label AND Key <> @Key
                """,
                new { Label = label, Key = current },
                transaction);
            if (taken != 0)
            {
                transaction.Commit();
                return false;
            }
        }

        var updated = connection.Execute(
            """
            UPDATE Property
            SET Label = @Label,
                ValueType = @ValueType,
                Formula = @Formula,
                Input = @Input,
                InputCondition = @InputCondition,
                Units = @Units,
                OrderIndex = @OrderIndex,
                FormPlacement = @FormPlacement,
                Locked = @Locked
            WHERE Key = @Key
              AND (@Renamed = 0 OR Locked = 0)
            """,
            new
            {
                Key = current,
                Label = label,
                ValueType = row.ValueType ?? "",
                Formula = row.Formula ?? "",
                Input = row.Input,
                InputCondition = row.InputCondition ?? "",
                Units = row.Units ?? "",
                OrderIndex = row.OrderIndex,
                FormPlacement = row.FormPlacement ?? "",
                Locked = row.Locked ? 1 : 0,
                Renamed = renamed ? 1 : 0
            },
            transaction);
        transaction.Commit();
        return updated == 1;
    }

    public bool WritePropertyLayerLock(string layer, bool locked)
    {
        var name = layer ?? "";
        if (name.Length == 0)
            return false;

        using var connection = Open();
        var updated = connection.Execute(
            """
            UPDATE Property
            SET Locked = @Locked
            WHERE Layer = @Layer
            """,
            new { Layer = name, Locked = locked ? 1 : 0 });
        return updated > 0;
    }

    public void RewritePropertyLabel(string previous, string next)
    {
        var oldName = previous ?? "";
        var newName = next ?? "";
        if (oldName.Length == 0 || newName.Length == 0)
            return;

        if (string.Equals(oldName, newName, StringComparison.Ordinal))
            return;

        if (oldName[0] == '!' || oldName[0] == '_')
            return;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var rows = connection.Query<PropertyFormula>(
            "SELECT Key, Formula FROM Property",
            transaction: transaction).ToList();
        foreach (var row in rows)
        {
            if (string.IsNullOrEmpty(row.Key))
                continue;

            var rewritten = Replace(row.Formula ?? "");
            if (string.Equals(rewritten, row.Formula ?? "", StringComparison.Ordinal))
                continue;

            connection.Execute(
                """
                UPDATE Property
                SET Formula = @Formula
                WHERE Key = @Key
                """,
                new { row.Key, Formula = rewritten },
                transaction);
        }

        transaction.Commit();

        string Replace(string expression)
        {
            var builder = new System.Text.StringBuilder(expression.Length);
            var cursor = 0;
            while (cursor < expression.Length)
            {
                var found = expression.IndexOf(oldName, cursor, StringComparison.Ordinal);
                if (found < 0)
                {
                    builder.Append(expression, cursor, expression.Length - cursor);
                    break;
                }

                var before = found == 0 ? '\0' : expression[found - 1];
                var afterAt = found + oldName.Length;
                var after = afterAt >= expression.Length ? '\0' : expression[afterAt];
                if (IsNamePart(before) || before == '!' || IsNamePart(after))
                {
                    builder.Append(expression, cursor, found - cursor + 1);
                    cursor = found + 1;
                    continue;
                }

                builder.Append(expression, cursor, found - cursor);
                builder.Append(newName);
                cursor = afterAt;
            }

            return builder.ToString();
        }

        static bool IsNamePart(char letter)
        {
            return letter == '_' || char.IsLetter(letter) || char.IsDigit(letter);
        }
    }

    public bool DeletePropertyRow(string key)
    {
        var current = key ?? "";
        if (current.Length == 0)
            return false;

        using var connection = Open();
        var deleted = connection.Execute(
            """
            DELETE FROM Property
            WHERE Key = @Key AND Locked = 0
            """,
            new { Key = current });
        return deleted == 1;
    }

    public bool ImportPropertyRows(IReadOnlyList<(string Layer, PropertyRecord Row)> rows)
    {
        if (rows is null)
            return false;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        foreach (var (layer, row) in rows)
        {
            if (row is null)
                continue;

            var name = layer ?? "";
            var label = row.Label ?? "";
            if (name.Length == 0)
                continue;

            connection.Execute(
                """
                INSERT INTO Property (
                    Key, Label, Layer, ValueType, Unit, Formula, Input,
                    InputCondition, Units, OrderIndex, FormPlacement, Locked)
                VALUES (
                    @Key, @Label, @Layer, @ValueType, '', @Formula, @Input,
                    @InputCondition, @Units, @OrderIndex, '', 0)
                ON CONFLICT(Label) DO UPDATE SET
                    Layer = excluded.Layer,
                    ValueType = excluded.ValueType,
                    Formula = excluded.Formula,
                    Input = excluded.Input,
                    InputCondition = excluded.InputCondition,
                    Units = excluded.Units,
                    OrderIndex = excluded.OrderIndex,
                    FormPlacement = '',
                    Locked = 0
                """,
                new
                {
                    Key = Guid.NewGuid().ToString(),
                    Label = label,
                    Layer = name,
                    ValueType = row.ValueType ?? "",
                    Formula = row.Formula ?? "",
                    Input = row.Input,
                    InputCondition = row.InputCondition ?? "",
                    Units = row.Units ?? "",
                    OrderIndex = row.OrderIndex
                },
                transaction);
        }

        transaction.Commit();
        return true;
    }

    private static string NextLabel(HashSet<string> labels)
    {
        if (!labels.Contains(""))
            return "";

        var index = 1;
        while (true)
        {
            var label = index.ToString(CultureInfo.InvariantCulture);
            if (!labels.Contains(label))
                return label;

            index++;
        }
    }

    private static PropertyRecord MapProperty(PropertyStored row)
    {
        return new PropertyRecord
        {
            Key = row.Key ?? "",
            Label = row.Label ?? "",
            Layer = row.Layer ?? "",
            ValueType = row.ValueType ?? "",
            Formula = row.Formula ?? "",
            Input = ToPropertyInt(row.Input),
            InputCondition = row.InputCondition ?? "",
            Units = row.Units ?? "",
            OrderIndex = ToPropertyInt(row.OrderIndex),
            FormPlacement = row.FormPlacement ?? "",
            Locked = row.Locked != 0
        };
    }

    private static int ToPropertyInt(long value)
    {
        if (value > int.MaxValue)
            return int.MaxValue;

        if (value < int.MinValue)
            return int.MinValue;

        return (int)value;
    }

    private sealed class PropertyStored
    {
        public string? Key { get; set; }

        public string? Label { get; set; }

        public string? Layer { get; set; }

        public string? ValueType { get; set; }

        public string? Formula { get; set; }

        public long Input { get; set; }

        public string? InputCondition { get; set; }

        public string? Units { get; set; }

        public long OrderIndex { get; set; }

        public string? FormPlacement { get; set; }

        public long Locked { get; set; }
    }

    private sealed class PropertyLock
    {
        public string? Label { get; set; }

        public long Locked { get; set; }
    }

    private sealed class PropertyFormula
    {
        public string? Key { get; set; }

        public string? Formula { get; set; }
    }
}
