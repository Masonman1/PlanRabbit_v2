using System.Text;
using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppCatalog
{
    public const string ScaffoldName = "Name";

    public const string ScaffoldColor = "Color";

    public const string ScaffoldTakeoff = "Takeoff";

    public const string ScaffoldIncludeOnProposal = "IncludeOnProposal";

    public const string ScaffoldIsAlternate = "IsAlternate";

    internal void EnsureScaffoldingProperties(SqliteConnection connection)
    {
        foreach (var row in Seeds())
        {
            connection.Execute(
                """
                INSERT INTO PropertyKey (Key, Label, ValueType, Unit)
                SELECT @Key, @Label, @ValueType, @Unit
                WHERE NOT EXISTS (
                    SELECT 1 FROM PropertyKey WHERE Key = @Key
                )
                """,
                row);
        }
    }

    public IReadOnlyList<PropertyKey> LoadScaffoldingProperties()
    {
        var stored = new Dictionary<string, PropertyKey>(StringComparer.Ordinal);
        foreach (var row in LoadPropertyKeys())
            stored[row.Key] = row;

        var rows = new List<PropertyKey>();
        foreach (var seed in Seeds())
        {
            if (stored.TryGetValue(seed.Key, out var row))
                rows.Add(row);
        }

        return rows;
    }

    public Dictionary<string, ScaffoldBag> LoadScaffoldBag()
    {
        using var connection = Open();
        var stored = ReadScaffoldBag(connection, null);
        var bag = new Dictionary<string, ScaffoldBag>(StringComparer.Ordinal);
        foreach (var seed in Seeds())
        {
            if (stored.TryGetValue(seed.Key, out var text) && TryUnpack(text, out var row))
                bag[seed.Key] = row;
            else
                bag[seed.Key] = new ScaffoldBag();
        }

        return bag;
    }

    public Dictionary<string, string> ReadFormText(string toolId)
    {
        var text = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var seed in Seeds())
            text[seed.Key] = "";

        if (string.IsNullOrEmpty(toolId))
            return text;

        using var connection = Open();
        foreach (var pair in ReadScaffoldBag(connection, null, toolId))
        {
            if (TryUnpack(pair.Value, out var row))
                text[pair.Key] = row.Value ?? "";
        }

        return text;
    }

    public void SaveToolBag(ToolTemplate tool, IReadOnlyDictionary<string, string> values)
    {
        if (values is null)
            throw new ArgumentNullException(nameof(values));

        if (!FromDefaultsForm())
            throw new InvalidOperationException("ToolTemplate default is closed.");

        if (tool is null || tool.IsDefault == 0 || string.IsNullOrEmpty(tool.Id))
            throw new InvalidOperationException("ToolTemplate default is closed.");

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var stored = connection.QuerySingleOrDefault<ToolTemplate>(
            """
            SELECT Id, Kind, Name, SourceId, IsDefault
            FROM ToolTemplate
            WHERE Id = @Id
            """,
            new { tool.Id },
            transaction);
        if (stored is null || stored.IsDefault == 0)
        {
            transaction.Rollback();
            throw new InvalidOperationException("ToolTemplate default is closed.");
        }

        values.TryGetValue(ScaffoldName, out var entered);
        var typed = (entered ?? "").Trim();
        var name = typed.Length == 0 ? FactoryName(stored.Kind) : typed;
        if (name.Length == 0)
        {
            transaction.Rollback();
            throw new InvalidOperationException("ToolTemplate default is closed.");
        }

        var updated = connection.Execute(
            """
            UPDATE ToolTemplate
            SET Name = @Name
            WHERE Id = @Id AND IsDefault <> 0
            """,
            new { Name = name, stored.Id },
            transaction);
        if (updated == 0)
        {
            transaction.Rollback();
            throw new InvalidOperationException("ToolTemplate default is closed.");
        }

        WriteScaffoldBag(connection, transaction, stored.Id, name, values);
        transaction.Commit();
        tool.Name = name;
    }

    public void SaveCustomTool(ToolTemplate tool, IReadOnlyDictionary<string, string> values)
    {
        if (values is null)
            throw new ArgumentNullException(nameof(values));

        if (tool is null || tool.IsDefault != 0 || string.IsNullOrEmpty(tool.Id))
            throw new InvalidOperationException("Tool is not stored.");

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var stored = connection.QuerySingleOrDefault<ToolTemplate>(
            """
            SELECT Id, Kind, Name, SourceId, IsDefault
            FROM ToolTemplate
            WHERE Id = @Id
            """,
            new { tool.Id },
            transaction);
        if (stored is null || stored.IsDefault != 0)
        {
            transaction.Rollback();
            throw new InvalidOperationException("Tool is not stored.");
        }

        values.TryGetValue(ScaffoldName, out var entered);
        var typed = (entered ?? "").Trim();
        var name = typed.Length == 0 ? (stored.Name ?? "") : typed;
        var updated = connection.Execute(
            """
            UPDATE ToolTemplate
            SET Name = @Name
            WHERE Id = @Id AND IsDefault = 0
            """,
            new { Name = name, stored.Id },
            transaction);
        if (updated == 0)
        {
            transaction.Rollback();
            throw new InvalidOperationException("Tool is not stored.");
        }

        WriteScaffoldBag(connection, transaction, stored.Id, name, values);
        transaction.Commit();
        tool.Name = name;
    }

    private static void WriteScaffoldBag(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string toolId,
        string name,
        IReadOnlyDictionary<string, string> values)
    {
        var bag = ReadScaffoldBag(connection, transaction, toolId);
        foreach (var seed in Seeds())
        {
            ScaffoldBag row;
            if (bag.TryGetValue(seed.Key, out var text) && TryUnpack(text, out var unpacked))
                row = unpacked;
            else
                row = new ScaffoldBag();

            if (string.Equals(seed.Key, ScaffoldName, StringComparison.Ordinal))
                row.Value = name;
            else if (values.TryGetValue(seed.Key, out var edited))
                row.Value = edited ?? "";

            connection.Execute(
                """
                INSERT INTO ToolBag (ToolId, PropertyKey, Value)
                VALUES (@ToolId, @PropertyKey, @Value)
                ON CONFLICT(ToolId, PropertyKey) DO UPDATE SET Value = excluded.Value
                """,
                new
                {
                    ToolId = toolId,
                    PropertyKey = seed.Key,
                    Value = Pack(row)
                },
                transaction);
        }
    }

    private static bool FromDefaultsForm()
    {
        var frames = new System.Diagnostics.StackTrace().GetFrames();
        if (frames is null)
            return false;

        var seenSave = false;
        foreach (var frame in frames)
        {
            var method = frame.GetMethod();
            if (method is null)
                continue;

            if (!seenSave)
            {
                if (string.Equals(method.Name, nameof(SaveToolBag), StringComparison.Ordinal)
                    && method.DeclaringType == typeof(AppCatalog))
                    seenSave = true;

                continue;
            }

            return string.Equals(method.Name, "EditDefaultTool", StringComparison.Ordinal)
                && method.DeclaringType is not null
                && string.Equals(method.DeclaringType.FullName, "Workbench.Editor.MainWindow", StringComparison.Ordinal);
        }

        return false;
    }

    private static string FactoryName(string kind)
    {
        if (string.Equals(kind, ToolTemplate.LinearKind, StringComparison.OrdinalIgnoreCase))
            return ToolTemplate.LinearName;

        return "";
    }

    public ToolTemplate CopyDefaultLinear()
    {
        using var connection = Open();
        var copy = new ToolTemplate
        {
            Id = Guid.NewGuid().ToString("N"),
            Kind = ToolTemplate.LinearKind,
            Name = ToolTemplate.LinearName,
            SourceId = ToolTemplate.LinearDefaultId,
            IsDefault = 0
        };

        using var transaction = connection.BeginTransaction();
        connection.Execute(
            """
            INSERT INTO ToolTemplate (Id, Kind, Name, SourceId, IsDefault)
            VALUES (@Id, @Kind, @Name, @SourceId, @IsDefault)
            """,
            copy,
            transaction);
        foreach (var seed in Seeds())
        {
            connection.Execute(
                """
                INSERT INTO ToolBag (ToolId, PropertyKey, Value)
                SELECT @Id, PropertyKey, Value
                FROM ToolBag
                WHERE ToolId = @SourceId AND PropertyKey = @PropertyKey
                """,
                new
                {
                    copy.Id,
                    SourceId = ToolTemplate.LinearDefaultId,
                    PropertyKey = seed.Key
                },
                transaction);
        }

        transaction.Commit();
        return copy;
    }

    private static Dictionary<string, string> ReadScaffoldBag(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string? toolId = null)
    {
        if (string.IsNullOrEmpty(toolId))
            toolId = ToolTemplate.LinearDefaultId;

        var stored = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in connection.Query<ToolBagRow>(
            """
            SELECT PropertyKey, Value
            FROM ToolBag
            WHERE ToolId = @ToolId
            """,
            new { ToolId = toolId },
            transaction))
        {
            if (IsScaffoldKey(row.PropertyKey))
                stored[row.PropertyKey] = row.Value ?? "";
        }

        return stored;
    }

    private static bool IsScaffoldKey(string key)
    {
        foreach (var seed in Seeds())
        {
            if (string.Equals(seed.Key, key, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    // ToolBag stores one text value per key. The form text, unit, and form-visibility flag share that value.
    private static string Pack(ScaffoldBag? row)
    {
        row ??= new ScaffoldBag();
        return string.Concat(
            "v=",
            Escape(row.Value),
            "\n",
            "u=",
            Escape(row.Unit),
            "\n",
            "f=",
            row.FormVisibility ? "1" : "0");
    }

    private static bool TryUnpack(string stored, out ScaffoldBag row)
    {
        row = new ScaffoldBag();
        var parts = stored.Split('\n');
        if (parts.Length != 3
            || !parts[0].StartsWith("v=", StringComparison.Ordinal)
            || !parts[1].StartsWith("u=", StringComparison.Ordinal)
            || !parts[2].StartsWith("f=", StringComparison.Ordinal))
            return false;

        if (parts[2].Length != 3 || (parts[2][2] != '0' && parts[2][2] != '1'))
            return false;

        row.Value = Unescape(parts[0][2..]);
        row.Unit = Unescape(parts[1][2..]);
        row.FormVisibility = parts[2][2] == '1';
        return true;
    }

    private static string Escape(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return "";

        return text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }

    private static string Unescape(string text)
    {
        var built = new StringBuilder(text.Length);
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] != '\\' || index + 1 >= text.Length)
            {
                built.Append(text[index]);
                continue;
            }

            index++;
            built.Append(text[index] == 'n' ? '\n' : text[index]);
        }

        return built.ToString();
    }

    private static IEnumerable<PropertyKey> Seeds()
    {
        yield return Seed(ScaffoldName, "Name", "text");
        yield return Seed(ScaffoldColor, "Color", "color");
        yield return Seed(ScaffoldTakeoff, "Takeoff / Qty", "number");
        yield return Seed(ScaffoldIncludeOnProposal, "Include on Proposal", "bool");
        yield return Seed(ScaffoldIsAlternate, "Is Alternate?", "bool");
    }

    private static PropertyKey Seed(string key, string label, string valueType)
    {
        return new PropertyKey
        {
            Key = key,
            Label = label,
            ValueType = valueType,
            Unit = ""
        };
    }

    public sealed class ScaffoldBag
    {
        public string Value { get; set; } = "";

        public string Unit { get; set; } = "";

        public bool FormVisibility { get; set; }
    }
}
