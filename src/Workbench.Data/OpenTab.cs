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
        return ReadFor(JobStore.OpenFolder);
    }

    public IReadOnlyList<OpenTabRow> ReadFor(string? folder)
    {
        if (!JobStore.IsJobOpen(JobStore.FolderOf(folder)))
            return Array.Empty<OpenTabRow>();

        using var connection = OpenFor(folder);
        RequireTabs(connection, null);
        var tabs = connection.Query<TabRecord>(
            "SELECT Ordinal, PageId, Active FROM OpenTab ORDER BY Ordinal").ToList();
        var folders = connection.Query<ExpandRecord>("SELECT Ordinal, FolderId FROM OpenTabExpand").ToList();
        var byOrdinal = new Dictionary<long, List<string>>();
        foreach (var expand in folders)
        {
            var id = expand.FolderId ?? "";
            if (id.Length == 0)
                continue;

            if (!byOrdinal.TryGetValue(expand.Ordinal, out var list))
            {
                list = new List<string>();
                byOrdinal[expand.Ordinal] = list;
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
        ReplaceFor(JobStore.OpenFolder, tabs);
    }

    public void ReplaceFor(string? folder, IReadOnlyList<OpenTabRow> tabs)
    {
        using var connection = OpenFor(folder);
        using var transaction = connection.BeginTransaction();
        RequireTabs(connection, transaction);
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
            foreach (var expanded in tab.Folders ?? Array.Empty<string>())
            {
                if (string.IsNullOrEmpty(expanded) || !seen.Add(expanded))
                    continue;

                connection.Execute(
                    """
                    INSERT INTO OpenTabExpand (Ordinal, FolderId)
                    VALUES (@Ordinal, @FolderId)
                    """,
                    new { Ordinal = ordinal, FolderId = expanded },
                    transaction);
            }
        }

        transaction.Commit();
    }

    private static void RequireTabs(SqliteConnection connection, SqliteTransaction? transaction)
    {
        JobSqlite.RequireColumns(connection, transaction, "OpenTab", "Ordinal", "PageId", "Active");
        JobSqlite.RequireColumns(connection, transaction, "OpenTabExpand", "Ordinal", "FolderId");
    }

    private static SqliteConnection Open()
    {
        return OpenFor(JobStore.OpenFolder);
    }

    private static SqliteConnection OpenFor(string? folder)
    {
        var path = JobStore.FolderOf(folder);
        if (!JobStore.IsJobOpen(path))
            throw new InvalidOperationException("A job is not open.");

        if (!JobStore.IsComplete(path))
            throw new ArgumentException("Incomplete job folder is refused.");

        return JobSqlite.Open(path, SqliteOpenMode.ReadWrite);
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
