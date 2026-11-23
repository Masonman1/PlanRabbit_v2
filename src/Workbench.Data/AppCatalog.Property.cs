using System.Data.Common;
using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public sealed class PropertyRecord
{
    public string Label { get; set; } = "";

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
    private enum SurfaceKind
    {
        Catalog,
        Closed,
        DefaultSet,
        Tool,
        Instance
    }

    private static SurfaceKind _surface = SurfaceKind.Catalog;

    private static string _surfaceToolId = "";

    private static GeometryInstance? _surfaceInstance;

    public readonly struct BagSurface
    {
        private readonly SurfaceKind _kind;

        private readonly string _toolId;

        private readonly GeometryInstance? _instance;

        private BagSurface(SurfaceKind kind, string toolId, GeometryInstance? instance)
        {
            _kind = kind;
            _toolId = toolId;
            _instance = instance;
        }

        public void Restore()
        {
            _surface = _kind;
            _surfaceToolId = _toolId;
            _surfaceInstance = _instance;
        }

        internal static BagSurface Capture()
        {
            return new BagSurface(_surface, _surfaceToolId, _surfaceInstance);
        }
    }

    public static BagSurface HoldSurface()
    {
        return BagSurface.Capture();
    }

    public static void SetCatalogSurface()
    {
        _surface = SurfaceKind.Catalog;
        _surfaceToolId = "";
        _surfaceInstance = null;
    }

    public static void SetClosedSurface()
    {
        _surface = SurfaceKind.Closed;
        _surfaceToolId = "";
        _surfaceInstance = null;
    }

    public static void SetDefaultSurface()
    {
        _surface = SurfaceKind.DefaultSet;
        _surfaceToolId = "";
        _surfaceInstance = null;
    }

    public static void SetToolSurface(string toolId)
    {
        _surface = SurfaceKind.Tool;
        _surfaceToolId = toolId ?? "";
        _surfaceInstance = null;
    }

    public static void SetInstanceSurface(GeometryInstance? instance)
    {
        _surface = SurfaceKind.Instance;
        _surfaceToolId = instance?.ToolId ?? "";
        _surfaceInstance = instance;
    }

    private static readonly (string Label, int OrderIndex)[] LinearDefaults =
    {
        ("!LinearTotal", 0),
        ("!PointCount", 1),
        ("!SegmentCount", 2)
    };

    private static void EnsureProperty(SqliteConnection connection)
    {
        connection.Execute("DROP TABLE IF EXISTS Property");
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS DefaultProperty (
                Label TEXT NOT NULL PRIMARY KEY,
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
        foreach (var seed in LinearDefaults)
        {
            connection.Execute(
                """
                INSERT INTO DefaultProperty (
                    Label, ValueType, Unit, Formula, Input,
                    InputCondition, Units, OrderIndex, FormPlacement, Locked)
                SELECT @Label, 'number', '', '', 0, '', '', @OrderIndex, '', 1
                WHERE NOT EXISTS (
                    SELECT 1 FROM DefaultProperty WHERE Label = @Label
                )
                """,
                new { seed.Label, seed.OrderIndex });
        }

        EnsureToolBag(connection);
    }

    public IReadOnlyList<PropertyRecord> ReadDefaultProperties()
    {
        using var connection = Open();
        return ReadStored(connection);
    }

    private static List<PropertyRecord> ReadStored(SqliteConnection connection)
    {
        var rows = connection.Query<PropertyStored>(
            """
            SELECT Label,
                   ValueType,
                   Formula,
                   Input,
                   InputCondition,
                   Units,
                   OrderIndex,
                   FormPlacement,
                   Locked
            FROM DefaultProperty
            ORDER BY OrderIndex, Label
            """);
        var records = new List<PropertyRecord>();
        foreach (var row in rows)
            records.Add(MapProperty(row));

        return records;
    }

    public string? AddPropertyRow(string layer, string? label = null)
    {
        _ = layer;
        if (_surface == SurfaceKind.Closed)
            return null;

        if (_surface == SurfaceKind.Tool)
            return AddToolBagRow(_surfaceToolId, label);

        if (_surface == SurfaceKind.Instance)
            return AddInstanceRow(label);

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var labels = connection.Query<string>(
            "SELECT Label FROM DefaultProperty",
            transaction: transaction).ToHashSet(StringComparer.Ordinal);
        string stored;
        if (label is null)
        {
            stored = NextLabel(labels);
        }
        else
        {
            stored = label.Trim();
            if (stored.Length == 0 || labels.Contains(stored) || ProtectedLabel(stored))
            {
                transaction.Commit();
                return null;
            }
        }

        var inserted = connection.Execute(
            """
            INSERT INTO DefaultProperty (
                Label, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked)
            VALUES (@Label, '', '', '', 0, '', '', 0, '', 0)
            """,
            new { Label = stored },
            transaction);
        if (inserted == 1)
            PushDefaultLabel(connection, transaction, stored);

        transaction.Commit();
        return inserted == 1 ? stored : null;
    }

    public bool WritePropertyRow(string key, PropertyRecord row)
    {
        if (row is null)
            return false;

        var current = key ?? "";
        var label = row.Label ?? "";
        if (current.Length == 0 || label.Length == 0)
            return false;

        if (ProtectedLabel(current) || ProtectedLabel(label))
            return false;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var stored = connection.QuerySingleOrDefault<PropertyLock>(
            """
            SELECT Label, Locked
            FROM DefaultProperty
            WHERE Label = @Label
            """,
            new { Label = current },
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
                FROM DefaultProperty
                WHERE Label = @Label
                """,
                new { Label = label },
                transaction);
            if (taken != 0)
            {
                transaction.Commit();
                return false;
            }
        }

        var updated = connection.Execute(
            """
            UPDATE DefaultProperty
            SET Label = @Label,
                ValueType = @ValueType,
                Formula = @Formula,
                Input = @Input,
                InputCondition = @InputCondition,
                Units = @Units,
                OrderIndex = @OrderIndex,
                FormPlacement = @FormPlacement,
                Locked = @Locked
            WHERE Label = @Current
              AND (@Renamed = 0 OR Locked = 0)
            """,
            new
            {
                Current = current,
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
        if (updated == 1)
        {
            if (renamed)
            {
                if (DeveloperModeOn(connection, transaction))
                    RewriteDeveloperFormulas(connection, transaction, current, label);
                else
                    RewriteDefaultFormulas(connection, transaction, current, label);

                PushDefaultRename(connection, transaction, current, label);
            }
            else
            {
                PushDefaultLabel(connection, transaction, label);
            }
        }

        transaction.Commit();
        return updated == 1;
    }

    public void RewritePropertyLabel(string previous, string next)
    {
        var oldName = previous ?? "";
        var newName = next ?? "";
        if (oldName.Length == 0 || newName.Length == 0)
            return;

        if (string.Equals(oldName, newName, StringComparison.Ordinal))
            return;

        if (ProtectedLabel(oldName) || ProtectedLabel(newName))
            return;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (DeveloperModeOn(connection, transaction))
            RewriteDeveloperFormulas(connection, transaction, oldName, newName);
        else
            RewriteDefaultFormulas(connection, transaction, oldName, newName);

        transaction.Commit();
    }

    private void RewriteDeveloperFormulas(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string previous,
        string next)
    {
        RewriteDefaultFormulas(connection, transaction, previous, next);
        RewriteToolFormulas(connection, transaction, null, previous, next);
        EachJob(connection, transaction, store => store.RewriteBagFormulas(previous, next));
    }

    private static void RewriteDefaultFormulas(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string previous,
        string next)
    {
        var rows = connection.Query<PropertyFormula>(
            "SELECT Label, Formula FROM DefaultProperty",
            transaction: transaction).ToList();
        foreach (var row in rows)
        {
            if (string.IsNullOrEmpty(row.Label))
                continue;

            var rewritten = ReplacePropertyLabel(row.Formula ?? "", previous, next);
            if (string.Equals(rewritten, row.Formula ?? "", StringComparison.Ordinal))
                continue;

            connection.Execute(
                """
                UPDATE DefaultProperty
                SET Formula = @Formula
                WHERE Label = @Label
                """,
                new { row.Label, Formula = rewritten },
                transaction);
        }
    }

    public static string ReplacePropertyLabel(string expression, string oldName, string newName)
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
            if (IsNamePart(before) || before == '!' || IsNamePart(after) || InsideLabel(expression, found))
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

        bool InsideLabel(string text, int found)
        {
            var window = found + newName.Length - 1;
            if (window >= text.Length)
                window = text.Length - 1;

            if (window < 0)
                return false;

            var cover = text.LastIndexOf(newName, window, StringComparison.Ordinal);
            if (cover < 0 || cover > found || cover + newName.Length < found + oldName.Length)
                return false;

            var head = cover == 0 ? '\0' : text[cover - 1];
            var tailAt = cover + newName.Length;
            var tail = tailAt >= text.Length ? '\0' : text[tailAt];
            return !IsNamePart(head) && head != '!' && !IsNamePart(tail);
        }

        static bool IsNamePart(char letter)
        {
            return letter == '_' || char.IsLetter(letter) || char.IsDigit(letter);
        }
    }

    public bool DeletePropertyRow(string key)
    {
        var current = key ?? "";
        if (current.Length == 0 || ProtectedLabel(current))
            return false;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var deleted = connection.Execute(
            """
            DELETE FROM DefaultProperty
            WHERE Label = @Label AND Locked = 0
            """,
            new { Label = current },
            transaction);
        if (deleted == 1)
            PushDefaultDelete(connection, transaction, current);

        transaction.Commit();
        return deleted == 1;
    }

    public bool ImportPropertyRows(IReadOnlyList<(string Layer, PropertyRecord Row)> rows)
    {
        if (rows is null)
            return false;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        foreach (var pair in rows)
        {
            var row = pair.Row;
            if (row is null)
                continue;

            var label = row.Label ?? "";
            if (label.Length == 0 || ProtectedLabel(label))
                continue;

            var locked = connection.ExecuteScalar<long>(
                """
                SELECT COUNT(*)
                FROM DefaultProperty
                WHERE Label = @Label AND Locked <> 0
                """,
                new { Label = label },
                transaction);
            if (locked != 0)
                continue;

            connection.Execute(
                """
                INSERT INTO DefaultProperty (
                    Label, ValueType, Unit, Formula, Input,
                    InputCondition, Units, OrderIndex, FormPlacement, Locked)
                VALUES (
                    @Label, @ValueType, '', @Formula, @Input,
                    @InputCondition, @Units, @OrderIndex, '', 0)
                ON CONFLICT(Label) DO UPDATE SET
                    ValueType = excluded.ValueType,
                    Formula = excluded.Formula,
                    Input = excluded.Input,
                    InputCondition = excluded.InputCondition,
                    Units = excluded.Units,
                    OrderIndex = excluded.OrderIndex,
                    FormPlacement = ''
                """,
                new
                {
                    Label = label,
                    ValueType = row.ValueType ?? "",
                    Formula = row.Formula ?? "",
                    Input = row.Input,
                    InputCondition = row.InputCondition ?? "",
                    Units = row.Units ?? "",
                    OrderIndex = row.OrderIndex
                },
                transaction);
            PushDefaultLabel(connection, transaction, label);
        }

        transaction.Commit();
        return true;
    }

    private string? AddInstanceRow(string? label)
    {
        var instance = _surfaceInstance;
        if (instance?.Bag is null || string.IsNullOrEmpty(instance.Id) || !JobStore.IsOpen)
            return null;

        var labels = instance.Bag.Values.Keys.ToHashSet(StringComparer.Ordinal);
        string stored;
        if (label is null)
        {
            stored = NextLabel(labels);
        }
        else
        {
            stored = label.Trim();
            if (stored.Length == 0 || labels.Contains(stored) || ProtectedLabel(stored))
                return null;
        }

        if (ProtectedLabel(stored) || labels.Contains(stored))
            return null;

        instance.Bag.Values[stored] = "";
        try
        {
            var path = Path.Combine(JobStore.OpenFolder, "project.sqlite");
            new GeometryStore(path).WriteInstance(instance);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            instance.Bag.Values.Remove(stored);
            return null;
        }

        return stored;
    }

    public static bool ProtectedLabel(string label)
    {
        return label.Length > 0 && (label[0] == '_' || label[0] == '!');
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
            Label = row.Label ?? "",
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
        public string? Label { get; set; }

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
        public string? Label { get; set; }

        public string? Formula { get; set; }
    }
}
