using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public sealed class PageGroupRow
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public string ParentId { get; set; } = "";
}

public sealed class PageGroupPageRow
{
    public string PageId { get; set; } = "";

    public string Title { get; set; } = "";

    public string GroupId { get; set; } = "";

    public string GroupName { get; set; } = "";
}

public partial class PageGroup
{
    public string Add(string? name, string? parentId)
    {
        var id = Guid.NewGuid().ToString("D");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        RequireGroups(connection, transaction);
        Insert(connection, transaction, id, name, parentId);
        transaction.Commit();
        return id;
    }

    public void Save(string? id, string? name, string? parentId)
    {
        var groupId = RequiredId(id, "A group is required.");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        RequireGroups(connection, transaction);
        if (!GroupExists(connection, transaction, groupId))
            throw new InvalidOperationException("Group is not stored.");

        var storedName = RequiredName(name);
        var parent = NormalizeParent(parentId);
        RefuseParent(connection, transaction, groupId, parent);
        var updated = connection.Execute(
            """
            UPDATE PageGroup
            SET Name = @storedName,
                ParentId = @parent
            WHERE Id = @groupId
            """,
            new { storedName, parent = ParentValue(parent), groupId },
            transaction);
        if (updated != 1)
            throw new InvalidOperationException("Group was not stored.");

        transaction.Commit();
    }

    // Writes the membership row only. Page.FilePath and the TIFF under pages/ stay.
    public void MovePage(string? pageId, string? groupId)
    {
        var page = RequiredId(pageId, "A page is required.");
        var group = RequiredId(groupId, "A group is required.");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        RequireGroups(connection, transaction);
        RequirePage(connection, transaction);
        if (!PageExists(connection, transaction, page))
            throw new InvalidOperationException("Page is not stored.");

        if (!GroupExists(connection, transaction, group))
            throw new InvalidOperationException("Group is not stored.");

        connection.Execute(
            """
            INSERT INTO PageGroupPage (PageId, GroupId)
            VALUES (@page, @group)
            ON CONFLICT(PageId) DO UPDATE SET GroupId = excluded.GroupId
            """,
            new { page, group },
            transaction);
        transaction.Commit();
    }

    // Removes the membership row only. Page.FilePath and the TIFF under pages/ stay.
    public void ClearPage(string? pageId)
    {
        var page = RequiredId(pageId, "A page is required.");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        RequireGroups(connection, transaction);
        RequirePage(connection, transaction);
        if (!PageExists(connection, transaction, page))
            throw new InvalidOperationException("Page is not stored.");

        connection.Execute(
            "DELETE FROM PageGroupPage WHERE PageId = @page",
            new { page },
            transaction);

        transaction.Commit();
    }

    // Removes the group row and its membership. Each child ParentId becomes this group's ParentId. The TIFF stays.
    public void Delete(string? id)
    {
        var groupId = RequiredId(id, "A group is required.");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        RequireGroups(connection, transaction);
        if (!GroupExists(connection, transaction, groupId))
            throw new InvalidOperationException("Group is not stored.");

        var parent = connection.QuerySingleOrDefault<string>(
            "SELECT ParentId FROM PageGroup WHERE Id = @groupId",
            new { groupId },
            transaction);
        connection.Execute(
            "UPDATE PageGroup SET ParentId = @parent WHERE ParentId = @groupId",
            new { parent, groupId },
            transaction);
        connection.Execute(
            "DELETE FROM PageGroupPage WHERE GroupId = @groupId",
            new { groupId },
            transaction);

        var removed = connection.Execute(
            "DELETE FROM PageGroup WHERE Id = @groupId",
            new { groupId },
            transaction);
        if (removed != 1)
            throw new InvalidOperationException("Group was not removed.");

        transaction.Commit();
    }

    public IReadOnlyList<PageGroupRow> List()
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        RequireGroups(connection, transaction);
        var rows = connection.Query<PageGroupRow>(
            """
            SELECT Id,
                   Name,
                   IFNULL(ParentId, '') AS ParentId
            FROM PageGroup
            ORDER BY Name, Id
            """,
            transaction: transaction).AsList();
        transaction.Commit();
        return rows;
    }

    public IReadOnlyList<PageGroupPageRow> Pages()
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        RequireGroups(connection, transaction);
        RequirePage(connection, transaction);

        var rows = connection.Query<PageGroupPageRow>(
            """
            SELECT p.Id AS PageId,
                   IFNULL(p.Title, '') AS Title,
                   IFNULL(m.GroupId, '') AS GroupId,
                   IFNULL(g.Name, '') AS GroupName
            FROM Page p
            LEFT JOIN PageGroupPage m ON m.PageId = p.Id
            LEFT JOIN PageGroup g ON g.Id = m.GroupId
            ORDER BY p.SortOrder, p.Id
            """,
            transaction: transaction).AsList();
        transaction.Commit();
        return rows;
    }

    private static void Insert(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string id,
        string? name,
        string? parentId)
    {
        var storedName = RequiredName(name);
        var parent = NormalizeParent(parentId);
        RefuseParent(connection, transaction, id, parent);
        connection.Execute(
            """
            INSERT INTO PageGroup (Id, Name, ParentId)
            VALUES (@id, @storedName, @parent)
            """,
            new { id, storedName, parent = ParentValue(parent) },
            transaction);
    }

    private static void RefuseParent(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string id,
        string parent)
    {
        if (parent.Length == 0)
            return;

        if (parent == id)
            throw new ArgumentException("A group cannot be its own parent.");

        if (!GroupExists(connection, transaction, parent))
            throw new ArgumentException("Parent group is not stored.");

        if (SitsUnder(connection, transaction, id, parent))
            throw new ArgumentException("Parent is already under this group.");
    }

    private static bool SitsUnder(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string id,
        string parent)
    {
        var current = parent;
        var seen = new List<string>();
        while (current.Length > 0)
        {
            if (current == id || seen.Contains(current))
                return true;

            seen.Add(current);
            var next = connection.QuerySingleOrDefault<string>(
                "SELECT ParentId FROM PageGroup WHERE Id = @current",
                new { current },
                transaction);
            current = next ?? "";
        }

        return false;
    }

    private static bool GroupExists(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string id)
    {
        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM PageGroup WHERE Id = @id",
            new { id },
            transaction);
        return count != 0;
    }

    private static bool PageExists(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string pageId)
    {
        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM Page WHERE Id = @pageId",
            new { pageId },
            transaction);
        return count != 0;
    }

    private static void RequireGroups(SqliteConnection connection, SqliteTransaction transaction)
    {
        RequireColumns(connection, transaction, "PageGroup", "Id", "Name", "ParentId");
        RequireColumns(connection, transaction, "PageGroupPage", "PageId", "GroupId");
    }

    private static void RequirePage(SqliteConnection connection, SqliteTransaction transaction)
    {
        RequireColumns(
            connection,
            transaction,
            "Page",
            "Id",
            "SortOrder",
            "Title",
            "FilePath",
            "Dpi",
            "SourcePath",
            "SourcePageIndex",
            "PixelWidth",
            "PixelHeight",
            "Photometric",
            "Rotation",
            "WidthInches",
            "HeightInches",
            "LevelDegrees");
    }

    private static void RequireColumns(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string table,
        params string[] columns)
    {
        if (!JobSqlite.TableExists(connection, transaction, table))
            throw new InvalidOperationException(table + " is missing.");

        foreach (var column in columns)
        {
            var present = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM pragma_table_info('" + table + "') WHERE name = '" + column + "'",
                transaction: transaction);
            if (present == 0)
                throw new InvalidOperationException(table + " is missing " + column + ".");
        }
    }

    private static string RequiredName(string? name)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
            throw new ArgumentException("A name is required.");

        return trimmed;
    }

    private static string RequiredId(string? id, string message)
    {
        var trimmed = id?.Trim() ?? "";
        if (trimmed.Length == 0)
            throw new ArgumentException(message);

        return trimmed;
    }

    private static string NormalizeParent(string? parentId)
    {
        return string.IsNullOrWhiteSpace(parentId) ? "" : parentId.Trim();
    }

    private static string? ParentValue(string parent)
    {
        return parent.Length == 0 ? null : parent;
    }

    private static SqliteConnection Open()
    {
        if (!JobStore.IsOpen || string.IsNullOrEmpty(JobStore.OpenFolder))
            throw new InvalidOperationException("A job is not open.");

        var folder = JobStore.OpenFolder;
        if (!JobStore.IsComplete(folder))
            throw new ArgumentException("Incomplete job folder is refused.");

        return Connect(folder);
    }

    private static SqliteConnection Connect(string jobFolder)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(jobFolder, "project.sqlite"),
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 1
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }
}
