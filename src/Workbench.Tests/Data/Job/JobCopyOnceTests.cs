using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Tests.Support;
using Xunit;

namespace Workbench.Tests.Data.Job;

public static class JobCopyOnceTests
{
    [Fact]
    public static void CopyOnceInsertsMissingKeysAndDoesNotOverwriteStoredValues()
    {
        using var workspace = new TempWorkspace("planrabbit-copy-once-");
        var catalogPath = Path.Combine(workspace.Root, "catalog.sqlite");
        TempCatalog.CreateCurrent(catalogPath);
        InsertRow(catalogPath, "ProjectTemplate", "Site", "template-site");
        InsertRow(catalogPath, "ProjectTemplate", "Note", "template-note");
        InsertRow(catalogPath, "ProjectTemplatePrice", "Labor", "10");
        var folder = JobFolder.Create(workspace.Root, 1000, "Copy");
        var databasePath = TempJob.DatabasePath(folder);
        var store = new JobStore(new AppCatalog(catalogPath));
        store.CopyOnce(folder);
        SqliteConnection.ClearAllPools();
        Assert.Equal("template-site", ReadRow(databasePath, "JobBag", "Site"));
        Assert.Equal("template-note", ReadRow(databasePath, "JobBag", "Note"));
        Assert.Equal("10", ReadRow(databasePath, "JobPrice", "Labor"));
        Assert.Null(FindRow(databasePath, "JobBag", "City"));
        Assert.Null(FindRow(databasePath, "JobPrice", "Material"));

        UpdateRow(databasePath, "JobBag", "Site", "kept-site");
        UpdateRow(databasePath, "JobPrice", "Labor", "kept-labor");
        UpdateRow(catalogPath, "ProjectTemplate", "Site", "overwrite-site");
        UpdateRow(catalogPath, "ProjectTemplatePrice", "Labor", "99");
        InsertRow(catalogPath, "ProjectTemplate", "City", "Austin");
        InsertRow(catalogPath, "ProjectTemplatePrice", "Material", "5");
        store.CopyOnce(folder);
        SqliteConnection.ClearAllPools();
        Assert.Equal("kept-site", ReadRow(databasePath, "JobBag", "Site"));
        Assert.Equal("template-note", ReadRow(databasePath, "JobBag", "Note"));
        Assert.Equal("Austin", ReadRow(databasePath, "JobBag", "City"));
        Assert.Equal("kept-labor", ReadRow(databasePath, "JobPrice", "Labor"));
        Assert.Equal("5", ReadRow(databasePath, "JobPrice", "Material"));
    }

    private static void InsertRow(string path, string table, string key, string value)
    {
        using var connection = TempCatalog.OpenFile(path);
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO " + table + " (Key, Value) VALUES ($key, $value)";
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        command.ExecuteNonQuery();
    }

    private static void UpdateRow(string path, string table, string key, string value)
    {
        using var connection = TempCatalog.OpenFile(path);
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE " + table + " SET Value = $value WHERE Key = $key";
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        Assert.Equal(1, command.ExecuteNonQuery());
    }

    private static string ReadRow(string path, string table, string key)
    {
        var value = FindRow(path, table, key);
        Assert.True(value is not null, key);
        return value!;
    }

    private static string? FindRow(string path, string table, string key)
    {
        using var connection = TempCatalog.OpenRead(path);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Value FROM " + table + " WHERE Key = $key";
        command.Parameters.AddWithValue("$key", key);
        return command.ExecuteScalar() as string;
    }
}
