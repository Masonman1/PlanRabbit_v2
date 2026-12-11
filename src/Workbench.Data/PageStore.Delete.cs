using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class PageStore
{
    public string? DeleteFor(string? folder, string pageId, bool deleteTiff)
    {
        var path = JobStore.FolderOf(folder);
        if (string.IsNullOrEmpty(path))
            throw new InvalidOperationException("A job is not open.");

        if (string.IsNullOrEmpty(pageId))
            throw new ArgumentException("A page is required.");

        if (!JobStore.IsComplete(path))
            throw new ArgumentException("Incomplete job folder is refused.");

        using var connection = Connect(path);
        using var transaction = connection.BeginTransaction();
        RequirePage(connection, transaction);

        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM Page WHERE Id = @pageId",
            new { pageId },
            transaction);
        if (count == 0)
            return "Page is not stored.";

        var filePath = connection.ExecuteScalar<string>(
            "SELECT FilePath FROM Page WHERE Id = @pageId",
            new { pageId },
            transaction);
        if (string.IsNullOrEmpty(filePath))
            return "Page file is missing.";

        RemoveGeometry(connection, transaction, pageId);
        RemovePageLinks(connection, transaction, pageId);
        var removed = connection.Execute(
            "DELETE FROM Page WHERE Id = @pageId",
            new { pageId },
            transaction);
        if (removed != 1)
            throw new InvalidOperationException("Page was not removed.");

        if (deleteTiff && TryTiffUnderPages(path, filePath, out var fullPath) && File.Exists(fullPath))
        {
            File.Delete(fullPath);
            Ingest.RemoveRawPalettes(new[] { fullPath });
        }

        transaction.Commit();
        return null;
    }

    // Same last-section rule as GeometryStore.DeleteSection: the instance and its bag go only when no section remains.
    private static void RemoveGeometry(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string pageId)
    {
        if (!JobSqlite.TableExists(connection, transaction, "GeometryInstance")
            && !JobSqlite.TableExists(connection, transaction, "GeometryBag")
            && !JobSqlite.TableExists(connection, transaction, "GeometrySection")
            && !JobSqlite.TableExists(connection, transaction, "GeometryPoint")
            && !JobSqlite.TableExists(connection, transaction, "GeometryEdgeFlag"))
            return;

        JobSqlite.RequireColumns(connection, transaction, "GeometrySection", "Id", "InstanceId", "PageId", "Length", "Closed");
        JobSqlite.RequireColumns(connection, transaction, "GeometryPoint", "SectionId", "Ordinal", "X", "Y");
        JobSqlite.RequireColumns(connection, transaction, "GeometryEdgeFlag", "SectionId", "Ordinal", "Flag");
        PropertyNameColumn.UseName(connection, transaction, "GeometryBag");
        JobSqlite.RequireColumns(
            connection,
            transaction,
            "GeometryBag",
            "InstanceId",
            "Name",
            "Formula",
            "InputUnits",
            "Units",
            "Locked",
            "Input",
            "AdvancedGroup");
        JobSqlite.RequireColumns(connection, transaction, "GeometryInstance", "Id", "ToolId", "Type");

        var sections = connection.Query<SectionDeleteRow>(
            "SELECT Id, InstanceId FROM GeometrySection WHERE PageId = @pageId",
            new { pageId },
            transaction).AsList();

        foreach (var section in sections)
        {
            connection.Execute(
                "DELETE FROM GeometryPoint WHERE SectionId = @Id",
                new { section.Id },
                transaction);
            connection.Execute(
                "DELETE FROM GeometryEdgeFlag WHERE SectionId = @Id",
                new { section.Id },
                transaction);
        }

        connection.Execute(
            "DELETE FROM GeometrySection WHERE PageId = @pageId",
            new { pageId },
            transaction);

        foreach (var instanceId in InstanceIds(sections))
        {
            var remaining = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM GeometrySection WHERE InstanceId = @instanceId",
                new { instanceId },
                transaction);
            if (remaining != 0)
                continue;

            connection.Execute(
                "DELETE FROM GeometryBag WHERE InstanceId = @instanceId",
                new { instanceId },
                transaction);
            DeleteInstancePageRows(
                connection,
                transaction,
                "DELETE FROM GeometryInstancePage WHERE InstanceId = @instanceId",
                new { instanceId });
            connection.Execute(
                "DELETE FROM GeometryInstance WHERE Id = @instanceId",
                new { instanceId },
                transaction);
        }
    }

    private static List<string> InstanceIds(List<SectionDeleteRow> sections)
    {
        var ids = new List<string>();
        foreach (var section in sections)
        {
            var id = section.InstanceId ?? "";
            if (ids.Contains(id))
                continue;

            ids.Add(id);
        }

        return ids;
    }

    private static void RemovePageLinks(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string pageId)
    {
        JobSqlite.RequireColumns(connection, transaction, "PageScale", "PageId", "FeetPerPaperInch", "Caption");
        JobSqlite.RequireColumns(
            connection,
            transaction,
            "PageOverlay",
            "Id",
            "HostPageId",
            "SourcePageId");
        JobSqlite.RequireColumns(connection, transaction, "PageGroupPage", "PageId", "GroupId");
        connection.Execute(
            "DELETE FROM PageScale WHERE PageId = @pageId",
            new { pageId },
            transaction);
        connection.Execute(
            "DELETE FROM PageOverlay WHERE HostPageId = @pageId OR SourcePageId = @pageId",
            new { pageId },
            transaction);
        connection.Execute(
            "DELETE FROM PageGroupPage WHERE PageId = @pageId",
            new { pageId },
            transaction);
        DeleteInstancePageRows(
            connection,
            transaction,
            "DELETE FROM GeometryInstancePage WHERE PageId = @pageId",
            new { pageId });
        DeleteOpenTabs(connection, transaction, pageId);
    }

    private static void DeleteOpenTabs(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string pageId)
    {
        JobSqlite.RequireColumns(connection, transaction, "OpenTab", "Ordinal", "PageId", "Active");
        JobSqlite.RequireColumns(connection, transaction, "OpenTabExpand", "Ordinal", "FolderId");
        connection.Execute(
            """
            DELETE FROM OpenTabExpand
            WHERE Ordinal IN (SELECT Ordinal FROM OpenTab WHERE PageId = @pageId)
            """,
            new { pageId },
            transaction);
        connection.Execute(
            "DELETE FROM OpenTab WHERE PageId = @pageId",
            new { pageId },
            transaction);
    }

    // A job with no GeometryInstancePage table has no rows to delete.
    private static void DeleteInstancePageRows(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sql,
        object parameters)
    {
        if (!JobSqlite.TableExists(connection, transaction, "GeometryInstancePage"))
            return;

        JobSqlite.RequireColumns(
            connection,
            transaction,
            "GeometryInstancePage",
            "InstanceId",
            "PageId",
            "Visible");
        connection.Execute(sql, parameters, transaction);
    }

    private static SqliteConnection Connect(string jobFolder)
    {
        // Foreign keys stay off. The delete removes the page row and the rows that name it.
        return JobSqlite.Open(
            jobFolder,
            SqliteOpenMode.ReadWrite,
            foreignKeys: false,
            disposeOnOpenFailure: false);
    }

    private sealed class SectionDeleteRow
    {
        public long Id { get; set; }

        public string InstanceId { get; set; } = "";
    }
}
