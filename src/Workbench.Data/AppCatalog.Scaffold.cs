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
        var stored = LoadPropertyKeys();
        var rows = new List<PropertyKey>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var seed in Seeds())
        {
            foreach (var row in stored)
            {
                if (!string.Equals(row.Key, seed.Key, StringComparison.Ordinal))
                    continue;

                rows.Add(row);
                seen.Add(row.Key);
                break;
            }
        }

        foreach (var row in stored)
        {
            if (string.IsNullOrEmpty(row.Key) || !seen.Add(row.Key))
                continue;

            rows.Add(row);
        }

        return rows;
    }

    public void SaveKey(PropertyKey key)
    {
        if (key is null || string.IsNullOrEmpty(key.Key))
            throw new ArgumentException("Key is missing.");

        using var connection = Open();
        connection.Execute(
            """
            INSERT INTO PropertyKey (Key, Label, ValueType, Unit)
            VALUES (@Key, @Label, @ValueType, @Unit)
            ON CONFLICT(Key) DO UPDATE SET
                Label = excluded.Label,
                ValueType = excluded.ValueType,
                Unit = excluded.Unit
            """,
            new
            {
                key.Key,
                Label = key.Label ?? "",
                ValueType = key.ValueType ?? "",
                Unit = key.Unit ?? ""
            });
    }

    public Dictionary<string, ScaffoldBag> LoadScaffoldBag()
    {
        var bag = new Dictionary<string, ScaffoldBag>(StringComparer.Ordinal);
        foreach (var seed in Seeds())
            bag[seed.Key] = new ScaffoldBag();

        return bag;
    }

    public Dictionary<string, string> ReadFormText(string toolId)
    {
        _ = toolId;
        var text = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var seed in Seeds())
            text[seed.Key] = "";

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

        transaction.Commit();
        tool.Name = name;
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
