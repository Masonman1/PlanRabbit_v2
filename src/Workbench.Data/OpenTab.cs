using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public sealed class OpenTabRow
{
    public string PageId { get; set; } = "";

    public bool Active { get; set; }

    public IReadOnlyList<string> Folders { get; set; } = Array.Empty<string>();
}

public sealed class OpenTab
{
    public IReadOnlyList<OpenTabRow> Read()
    {
        if (!JobStore.IsOpen || string.IsNullOrEmpty(JobStore.OpenFolder))
            return Array.Empty<OpenTabRow>();

        using var connection = Open();
        if (!TableExists(connection, "OpenTab"))
            return Array.Empty<OpenTabRow>();

        var tabs = connection.Query<TabRecord>(
            "SELECT Ordinal, PageId, Active FROM OpenTab ORDER BY Ordinal").ToList();
        var folders = TableExists(connection, "OpenTabExpand")
            ? connection.Query<ExpandRecord>("SELECT Ordinal, FolderId FROM OpenTabExpand").ToList()
            : new List<ExpandRecord>();
        var byOrdinal = new Dictionary<long, List<string>>();
        foreach (var folder in folders)
        {
            var id = folder.FolderId ?? "";
            if (id.Length == 0)
                continue;

            if (!byOrdinal.TryGetValue(folder.Ordinal, out var list))
            {
                list = new List<string>();
                byOrdinal[folder.Ordinal] = list;
            }

            list.Add(id);
        }

        var rows = new List<OpenTabRow>(tabs.Count);
        foreach (var tab in tabs)
        {
            rows.Add(new OpenTabRow
            {
                PageId = tab.PageId ?? "",
                Active = tab.Active != 0,
                Folders = byOrdinal.TryGetValue(tab.Ordinal, out var list)
                    ? list
                    : Array.Empty<string>()
            });
        }

        return rows;
    }

    public void Replace(IReadOnlyList<OpenTabRow> tabs)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        Ensure(connection, transaction);
        connection.Execute("DELETE FROM OpenTabExpand", transaction: transaction);
        connection.Execute("DELETE FROM OpenTab", transaction: transaction);
        for (var ordinal = 0; ordinal < tabs.Count; ordinal++)
        {
            var tab = tabs[ordinal];
            connection.Execute(
                """
                INSERT INTO OpenTab (Ordinal, PageId, Active)
                VALUES (@Ordinal, @PageId, @Active)
                """,
                new
                {
                    Ordinal = ordinal,
                    PageId = tab.PageId ?? "",
                    Active = tab.Active ? 1 : 0
                },
                transaction);

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var folder in tab.Folders ?? Array.Empty<string>())
            {
                if (string.IsNullOrEmpty(folder) || !seen.Add(folder))
                    continue;

                connection.Execute(
                    """
                    INSERT INTO OpenTabExpand (Ordinal, FolderId)
                    VALUES (@Ordinal, @FolderId)
                    """,
                    new { Ordinal = ordinal, FolderId = folder },
                    transaction);
            }
        }

        transaction.Commit();
    }

    private static void Ensure(SqliteConnection connection, SqliteTransaction transaction)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS OpenTab (
                Ordinal INTEGER PRIMARY KEY,
                PageId TEXT NOT NULL,
                Active INTEGER NOT NULL
            )
            """,
            transaction: transaction);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS OpenTabExpand (
                Ordinal INTEGER NOT NULL,
                FolderId TEXT NOT NULL,
                PRIMARY KEY (Ordinal, FolderId)
            )
            """,
            transaction: transaction);
    }

    private static SqliteConnection Open()
    {
        if (!JobStore.IsOpen || string.IsNullOrEmpty(JobStore.OpenFolder))
            throw new InvalidOperationException("A job is not open.");

        var folder = JobStore.OpenFolder;
        if (!JobStore.IsComplete(folder))
            throw new ArgumentException("Incomplete job folder is refused.");

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(folder, "project.sqlite"),
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 1
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    private static bool TableExists(SqliteConnection connection, string name)
    {
        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @Name",
            new { Name = name });
        return count != 0;
    }

    private sealed class TabRecord
    {
        public long Ordinal { get; set; }

        public string PageId { get; set; } = "";

        public long Active { get; set; }
    }

    private sealed class ExpandRecord
    {
        public long Ordinal { get; set; }

        public string FolderId { get; set; } = "";
    }
}
