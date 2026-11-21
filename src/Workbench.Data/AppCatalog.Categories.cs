using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public sealed class CategoryGrid
{
    public List<PropertyCategoryRecord> Categories { get; } = new();

    public List<PropertyFieldRecord> Fields { get; } = new();
}

public sealed class PropertyCategoryRecord
{
    public string Name { get; set; } = "";

    public bool Locked { get; set; }

    public int SortOrder { get; set; }
}

public sealed class PropertyFieldRecord
{
    public string Key { get; set; } = "";

    public string Category { get; set; } = "";

    public string Name { get; set; } = "";

    public string InputUnit { get; set; } = "";

    public string OutputUnit { get; set; } = "";

    public bool Locked { get; set; }

    public bool JobLevel { get; set; }
}

public partial class AppCatalog
{
    public const string TakeoffCategoryName = "Takeoff Data";

    public const string LinearTotalKey = "LinearTotal";

    public const string LinearTotalName = "Linear Total";

    public CategoryGrid ReadCategoryGrid()
    {
        using var connection = Open();
        EnsureCategories(connection);
        using var transaction = connection.BeginTransaction();
        SeedCategories(connection, transaction);
        var grid = LoadCategoryGrid(connection, transaction);
        transaction.Commit();
        return grid;
    }

    public bool AddCategory(string name)
    {
        var trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0)
            return false;

        using var connection = Open();
        EnsureCategories(connection);
        using var transaction = connection.BeginTransaction();
        SeedCategories(connection, transaction);
        var added = connection.Execute(
            """
            INSERT INTO PropertyCategory (Name, Locked, SortOrder)
            SELECT @Name, 0, COALESCE((SELECT MAX(SortOrder) FROM PropertyCategory), -1) + 1
            WHERE NOT EXISTS (
                SELECT 1 FROM PropertyCategory WHERE Name = @Name
            )
            """,
            new { Name = trimmed },
            transaction);
        transaction.Commit();
        return added == 1;
    }

    public bool RenameCategory(string name, string next)
    {
        var current = name ?? "";
        var trimmed = (next ?? "").Trim();
        if (current.Length == 0 || trimmed.Length == 0)
            return false;

        if (string.Equals(current, trimmed, StringComparison.Ordinal))
            return true;

        if (string.Equals(current, TakeoffCategoryName, StringComparison.Ordinal))
            return false;

        using var connection = Open();
        EnsureCategories(connection);
        using var transaction = connection.BeginTransaction();
        SeedCategories(connection, transaction);
        var taken = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM PropertyCategory WHERE Name = @Name",
            new { Name = trimmed },
            transaction);
        if (taken != 0)
        {
            transaction.Commit();
            return false;
        }

        var renamed = connection.Execute(
            """
            UPDATE PropertyCategory
            SET Name = @Next
            WHERE Name = @Name AND Locked = 0
            """,
            new { Name = current, Next = trimmed },
            transaction);
        if (renamed == 0)
        {
            transaction.Commit();
            return false;
        }

        connection.Execute(
            """
            UPDATE PropertyField
            SET Category = @Next
            WHERE Category = @Name
            """,
            new { Name = current, Next = trimmed },
            transaction);
        transaction.Commit();
        return true;
    }

    public bool DeleteCategory(string name)
    {
        var current = (name ?? "").Trim();
        if (current.Length == 0 || string.Equals(current, TakeoffCategoryName, StringComparison.Ordinal))
            return false;

        using var connection = Open();
        EnsureCategories(connection);
        using var transaction = connection.BeginTransaction();
        SeedCategories(connection, transaction);
        var locked = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM PropertyCategory WHERE Name = @Name AND Locked <> 0",
            new { Name = current },
            transaction);
        var fields = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM PropertyField WHERE Category = @Name",
            new { Name = current },
            transaction);
        if (locked != 0 || fields != 0)
        {
            transaction.Commit();
            return false;
        }

        var deleted = connection.Execute(
            "DELETE FROM PropertyCategory WHERE Name = @Name AND Locked = 0",
            new { Name = current },
            transaction);
        transaction.Commit();
        return deleted == 1;
    }

    public bool AddField(string category, string name)
    {
        var group = (category ?? "").Trim();
        var trimmed = (name ?? "").Trim();
        if (group.Length == 0 || trimmed.Length == 0)
            return false;

        if (string.Equals(trimmed, LinearTotalKey, StringComparison.Ordinal)
            || string.Equals(trimmed, LinearTotalName, StringComparison.Ordinal))
            return false;

        using var connection = Open();
        EnsureCategories(connection);
        using var transaction = connection.BeginTransaction();
        SeedCategories(connection, transaction);
        var added = connection.Execute(
            """
            INSERT INTO PropertyField (Key, Category, Name, InputUnit, OutputUnit, Locked, JobLevel)
            SELECT @Key, @Category, @Name, '', '', 0, 0
            WHERE EXISTS (
                SELECT 1 FROM PropertyCategory WHERE Name = @Category
            )
            AND NOT EXISTS (
                SELECT 1 FROM PropertyField WHERE Key = @Key OR Name = @Name
            )
            """,
            new { Key = trimmed, Category = group, Name = trimmed },
            transaction);
        transaction.Commit();
        return added == 1;
    }

    public bool AddProperty(string category, string label)
    {
        var group = (category ?? "").Trim();
        var trimmed = (label ?? "").Trim();
        if (group.Length == 0 || trimmed.Length == 0)
            return false;

        var key = Guid.NewGuid().ToString();
        using var connection = Open();
        EnsureCategories(connection);
        using var transaction = connection.BeginTransaction();
        SeedCategories(connection, transaction);
        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in connection.Query<PropertyKey>(
            "SELECT Key, Label, ValueType, Unit FROM PropertyKey",
            transaction: transaction))
        {
            if (string.IsNullOrEmpty(row.Key))
                continue;

            known.Add(row.Key);
            if (string.Equals((row.Label ?? "").Trim(), trimmed, StringComparison.Ordinal))
            {
                transaction.Commit();
                return false;
            }
        }

        foreach (var row in connection.Query<FieldStored>(
            """
            SELECT Key, Category, Name, InputUnit, OutputUnit, Locked, JobLevel
            FROM PropertyField
            """,
            transaction: transaction))
        {
            if (string.IsNullOrEmpty(row.Key) || known.Contains(row.Key))
                continue;

            if (string.Equals((row.Name ?? "").Trim(), trimmed, StringComparison.Ordinal))
            {
                transaction.Commit();
                return false;
            }
        }

        var added = connection.Execute(
            """
            INSERT INTO PropertyField (Key, Category, Name, InputUnit, OutputUnit, Locked, JobLevel)
            SELECT @Key, @Category, @Name, '', '', 0, 0
            WHERE EXISTS (
                SELECT 1 FROM PropertyCategory WHERE Name = @Category
            )
            AND NOT EXISTS (
                SELECT 1 FROM PropertyField WHERE Key = @Key
            )
            """,
            new { Key = key, Category = group, Name = trimmed },
            transaction);
        if (added != 1)
        {
            transaction.Commit();
            return false;
        }

        connection.Execute(
            """
            INSERT INTO PropertyKey (Key, Label, ValueType, Unit)
            VALUES (@Key, @Label, '', '')
            """,
            new { Key = key, Label = trimmed },
            transaction);
        transaction.Commit();
        return true;
    }

    public bool RenameField(string key, string name)
    {
        var current = key ?? "";
        var trimmed = (name ?? "").Trim();
        if (current.Length == 0 || trimmed.Length == 0)
            return false;

        if (string.Equals(current, LinearTotalKey, StringComparison.Ordinal))
            return false;

        using var connection = Open();
        EnsureCategories(connection);
        using var transaction = connection.BeginTransaction();
        SeedCategories(connection, transaction);
        var row = connection.QuerySingleOrDefault<FieldStored>(
            """
            SELECT Key, Category, Name, InputUnit, OutputUnit, Locked, JobLevel
            FROM PropertyField
            WHERE Key = @Key
            """,
            new { Key = current },
            transaction);
        if (row is null || row.Locked != 0 || row.JobLevel != 0)
        {
            transaction.Commit();
            return false;
        }

        if (string.Equals(row.Name, trimmed, StringComparison.Ordinal))
        {
            transaction.Commit();
            return true;
        }

        var taken = connection.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM PropertyField
            WHERE Key <> @Key AND (Name = @Name OR Key = @Name)
            """,
            new { Key = current, Name = trimmed },
            transaction);
        if (taken != 0)
        {
            transaction.Commit();
            return false;
        }

        var renamed = connection.Execute(
            """
            UPDATE PropertyField
            SET Name = @Name
            WHERE Key = @Key AND Locked = 0 AND JobLevel = 0
            """,
            new { Key = current, Name = trimmed },
            transaction);
        transaction.Commit();
        return renamed == 1;
    }

    public bool DeleteField(string key)
    {
        var current = key ?? "";
        if (current.Length == 0 || string.Equals(current, LinearTotalKey, StringComparison.Ordinal))
            return false;

        using var connection = Open();
        EnsureCategories(connection);
        using var transaction = connection.BeginTransaction();
        SeedCategories(connection, transaction);
        var deleted = connection.Execute(
            """
            DELETE FROM PropertyField
            WHERE Key = @Key AND Locked = 0 AND JobLevel = 0
            """,
            new { Key = current },
            transaction);
        transaction.Commit();
        return deleted == 1;
    }

    public void SaveUnits(string key, string inputUnit, string outputUnit)
    {
        var current = key ?? "";
        if (current.Length == 0)
            return;

        using var connection = Open();
        EnsureCategories(connection);
        using var transaction = connection.BeginTransaction();
        SeedCategories(connection, transaction);
        connection.Execute(
            """
            UPDATE PropertyField
            SET InputUnit = @InputUnit, OutputUnit = @OutputUnit
            WHERE Key = @Key
            """,
            new
            {
                Key = current,
                InputUnit = inputUnit ?? "",
                OutputUnit = outputUnit ?? ""
            },
            transaction);
        transaction.Commit();
    }

    public void SaveLocked(bool category, string name, bool locked)
    {
        var current = name ?? "";
        if (current.Length == 0)
            return;

        using var connection = Open();
        EnsureCategories(connection);
        using var transaction = connection.BeginTransaction();
        SeedCategories(connection, transaction);
        if (category)
        {
            connection.Execute(
                """
                UPDATE PropertyCategory
                SET Locked = @Locked
                WHERE Name = @Name
                """,
                new { Name = current, Locked = locked ? 1 : 0 },
                transaction);
        }
        else
        {
            connection.Execute(
                """
                UPDATE PropertyField
                SET Locked = @Locked
                WHERE Key = @Key
                """,
                new { Key = current, Locked = locked ? 1 : 0 },
                transaction);
        }

        transaction.Commit();
    }

    public void RewriteLabel(string previous, string next)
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
        var rows = connection.Query<Definition>(
            "SELECT Key, Kind, Expression FROM Definition",
            transaction: transaction).ToList();
        foreach (var row in rows)
        {
            if (string.IsNullOrEmpty(row.Key))
                continue;

            var rewritten = Replace(row.Expression ?? "");
            if (string.Equals(rewritten, row.Expression ?? "", StringComparison.Ordinal))
                continue;

            connection.Execute(
                """
                UPDATE Definition
                SET Expression = @Expression
                WHERE Key = @Key AND Kind = @Kind
                """,
                new { row.Key, row.Kind, Expression = rewritten },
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

    private static void EnsureCategories(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS PropertyCategory (
                Name TEXT NOT NULL PRIMARY KEY,
                Locked INTEGER NOT NULL,
                SortOrder INTEGER NOT NULL
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS PropertyField (
                Key TEXT NOT NULL PRIMARY KEY,
                Category TEXT NOT NULL,
                Name TEXT NOT NULL,
                InputUnit TEXT NOT NULL,
                OutputUnit TEXT NOT NULL,
                Locked INTEGER NOT NULL,
                JobLevel INTEGER NOT NULL
            )
            """);
        JobSqlite.RequireColumns(connection, null, "PropertyCategory", "Name", "Locked", "SortOrder");
        JobSqlite.RequireColumns(
            connection,
            null,
            "PropertyField",
            "Key",
            "Category",
            "Name",
            "InputUnit",
            "OutputUnit",
            "Locked",
            "JobLevel");
    }

    private static void SeedCategories(SqliteConnection connection, SqliteTransaction transaction)
    {
        connection.Execute(
            """
            INSERT INTO PropertyCategory (Name, Locked, SortOrder)
            SELECT @Name, 1, 0
            WHERE NOT EXISTS (
                SELECT 1 FROM PropertyCategory WHERE Name = @Name
            )
            """,
            new { Name = TakeoffCategoryName },
            transaction);
        connection.Execute(
            """
            UPDATE PropertyCategory
            SET Locked = 1
            WHERE Name = @Name
            """,
            new { Name = TakeoffCategoryName },
            transaction);
        connection.Execute(
            """
            INSERT INTO PropertyField (Key, Category, Name, InputUnit, OutputUnit, Locked, JobLevel)
            SELECT @Key, @Category, @Name, '', '', 1, 0
            WHERE NOT EXISTS (
                SELECT 1 FROM PropertyField WHERE Key = @Key
            )
            """,
            new
            {
                Key = LinearTotalKey,
                Category = TakeoffCategoryName,
                Name = LinearTotalName
            },
            transaction);
        connection.Execute(
            """
            UPDATE PropertyField
            SET Category = @Category, Name = @Name, Locked = 1
            WHERE Key = @Key
            """,
            new
            {
                Key = LinearTotalKey,
                Category = TakeoffCategoryName,
                Name = LinearTotalName
            },
            transaction);
    }

    private static CategoryGrid LoadCategoryGrid(SqliteConnection connection, SqliteTransaction transaction)
    {
        var grid = new CategoryGrid();
        foreach (var row in connection.Query<CategoryStored>(
            """
            SELECT Name, Locked, SortOrder
            FROM PropertyCategory
            ORDER BY SortOrder, Name
            """,
            transaction: transaction))
        {
            grid.Categories.Add(new PropertyCategoryRecord
            {
                Name = row.Name ?? "",
                Locked = row.Locked != 0,
                SortOrder = (int)row.SortOrder
            });
        }

        foreach (var row in connection.Query<FieldStored>(
            """
            SELECT Key, Category, Name, InputUnit, OutputUnit, Locked, JobLevel
            FROM PropertyField
            ORDER BY Name, Key
            """,
            transaction: transaction))
        {
            grid.Fields.Add(new PropertyFieldRecord
            {
                Key = row.Key ?? "",
                Category = row.Category ?? "",
                Name = row.Name ?? "",
                InputUnit = row.InputUnit ?? "",
                OutputUnit = row.OutputUnit ?? "",
                Locked = row.Locked != 0,
                JobLevel = row.JobLevel != 0
            });
        }

        return grid;
    }

    private sealed class CategoryStored
    {
        public string Name { get; set; } = "";

        public long Locked { get; set; }

        public long SortOrder { get; set; }
    }

    private sealed class FieldStored
    {
        public string Key { get; set; } = "";

        public string Category { get; set; } = "";

        public string Name { get; set; } = "";

        public string InputUnit { get; set; } = "";

        public string OutputUnit { get; set; } = "";

        public long Locked { get; set; }

        public long JobLevel { get; set; }
    }
}
