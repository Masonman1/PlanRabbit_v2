using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public sealed class AdvancedGroupRecord
{
    public string Name { get; set; } = "";

    public int Locked { get; set; }

    public int SortOrder { get; set; }

    public bool IsLocked => Locked != 0;
}

public partial class AppCatalog
{
    private static readonly string[] AdvancedGroupNames =
    {
        "Item",
        "Fill",
        "Other",
        "Work Breakdown Structure",
        "Estimating",
        "Takeoff Data",
        "Size",
        "Symbol Properties"
    };

    public IReadOnlyList<AdvancedGroupRecord> ReadAdvancedGroups()
    {
        using var connection = Open();
        EnsureAdvancedGroups(connection);
        return connection.Query<AdvancedGroupRecord>(
            """
            SELECT Name, Locked, SortOrder
            FROM AdvancedGroupList
            ORDER BY SortOrder, Name
            """).ToList();
    }

    public void AddAdvancedGroup(string? name)
    {
        var text = (name ?? "").Trim();
        if (text.Length == 0)
            throw new ArgumentException("A name is required.");

        using var connection = Open();
        EnsureAdvancedGroups(connection);
        using var transaction = connection.BeginTransaction();
        if (HasName(connection, transaction, text))
            throw new InvalidOperationException("The value was not saved.");

        var sort = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM AdvancedGroupList",
            transaction: transaction);
        var inserted = connection.Execute(
            """
            INSERT INTO AdvancedGroupList (Name, Locked, SortOrder)
            VALUES (@Name, 0, @SortOrder)
            """,
            new { Name = text, SortOrder = sort },
            transaction);
        if (inserted != 1)
            throw new InvalidOperationException("The value was not saved.");

        transaction.Commit();
    }

    public void DeleteAdvancedGroup(string? name)
    {
        var text = name ?? "";
        if (text.Length == 0)
            throw new ArgumentException("A name is required.");

        using var connection = Open();
        EnsureAdvancedGroups(connection);
        using var transaction = connection.BeginTransaction();
        var row = connection.QuerySingleOrDefault<AdvancedGroupRecord>(
            """
            SELECT Name, Locked, SortOrder
            FROM AdvancedGroupList
            WHERE Name = @Name
            """,
            new { Name = text },
            transaction);
        if (row is null || row.Locked != 0)
            throw new InvalidOperationException("The value was not saved.");

        connection.Execute(
            """
            UPDATE DefaultProperty
            SET AdvancedGroup = 'Other'
            WHERE AdvancedGroup = @Name
            """,
            new { Name = text },
            transaction);
        connection.Execute(
            """
            UPDATE ToolBag
            SET AdvancedGroup = 'Other'
            WHERE AdvancedGroup = @Name
            """,
            new { Name = text },
            transaction);
        var removed = connection.Execute(
            """
            DELETE FROM AdvancedGroupList
            WHERE Name = @Name AND Locked = 0
            """,
            new { Name = text },
            transaction);
        if (removed != 1)
            throw new InvalidOperationException("The value was not saved.");

        var names = connection.Query<string>(
            """
            SELECT Name
            FROM AdvancedGroupList
            ORDER BY SortOrder, Name
            """,
            transaction: transaction).ToList();
        WriteOrder(connection, transaction, names);
        transaction.Commit();
    }

    public void WriteAdvancedGroupOrder(IReadOnlyList<string>? names)
    {
        if (names is null)
            throw new ArgumentNullException(nameof(names));

        using var connection = Open();
        EnsureAdvancedGroups(connection);
        using var transaction = connection.BeginTransaction();
        var stored = connection.Query<string>(
            "SELECT Name FROM AdvancedGroupList",
            transaction: transaction).ToList();
        if (!SameNames(stored, names))
            throw new InvalidOperationException("The value was not saved.");

        WriteOrder(connection, transaction, names);
        transaction.Commit();
    }

    private static void EnsureAdvancedGroups(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS AdvancedGroupList (
                Name TEXT NOT NULL PRIMARY KEY,
                Locked INTEGER NOT NULL,
                SortOrder INTEGER NOT NULL
            )
            """);
        using var transaction = connection.BeginTransaction();
        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM AdvancedGroupList",
            transaction: transaction);
        if (count == 0)
        {
            for (var i = 0; i < AdvancedGroupNames.Length; i++)
            {
                connection.Execute(
                    """
                    INSERT INTO AdvancedGroupList (Name, Locked, SortOrder)
                    VALUES (@Name, 1, @SortOrder)
                    """,
                    new { Name = AdvancedGroupNames[i], SortOrder = i },
                    transaction);
            }
        }

        transaction.Commit();
    }

    private static bool HasName(SqliteConnection connection, SqliteTransaction transaction, string name)
    {
        var rows = connection.Query<string>(
            "SELECT Name FROM AdvancedGroupList",
            transaction: transaction);
        foreach (var row in rows)
        {
            if (string.Equals(row, name, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool SameNames(IReadOnlyList<string> stored, IReadOnlyList<string> names)
    {
        if (names.Count != stored.Count)
            return false;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            var text = name ?? "";
            if (!seen.Add(text))
                return false;

            var found = false;
            foreach (var have in stored)
            {
                if (string.Equals(have, text, StringComparison.Ordinal))
                {
                    found = true;
                    break;
                }
            }

            if (!found)
                return false;
        }

        return true;
    }

    private static void WriteOrder(
        SqliteConnection connection,
        SqliteTransaction transaction,
        IReadOnlyList<string> names)
    {
        for (var i = 0; i < names.Count; i++)
        {
            connection.Execute(
                """
                UPDATE AdvancedGroupList
                SET SortOrder = @SortOrder
                WHERE Name = @Name
                """,
                new { Name = names[i], SortOrder = i },
                transaction);
        }
    }
}
