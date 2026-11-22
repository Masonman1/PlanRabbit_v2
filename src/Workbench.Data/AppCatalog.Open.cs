using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppCatalog
{
    private readonly string _databasePath;

    public AppCatalog()
        : this(DefaultPath())
    {
    }

    public AppCatalog(string databasePath)
    {
        _databasePath = databasePath;
    }

    public static string DefaultPath()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root, "PlanRabbit", "catalog.sqlite");
    }

    public SqliteConnection Open()
    {
        var folder = Path.GetDirectoryName(_databasePath);
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        RequireCatalog(connection);
        RequireDefaultStore(connection);
        EnsureScaffoldingProperties(connection);
        EnsureLinearDefault(connection);
        EnsureProperty(connection);
        return connection;
    }

    private static void RequireCatalog(SqliteConnection connection)
    {
        JobSqlite.RequireColumns(connection, null, "PropertyKey", "Key", "Label", "ValueType", "Unit");
        JobSqlite.RequireColumns(connection, null, "Definition", "Key", "Kind", "Expression");
        JobSqlite.RequireColumns(connection, null, "Preference", "Key", "Value");
        JobSqlite.RequireColumns(connection, null, "Store", "Path", "IsDefault", "SortOrder");
        JobSqlite.RequireColumns(connection, null, "ToolTemplate", "Id", "Kind", "Name", "SourceId", "IsDefault");
        JobSqlite.RequireColumns(connection, null, "ToolBag", "ToolId", "PropertyKey", "Value");
        JobSqlite.RequireColumns(connection, null, "ProjectTemplate", "Key", "Value");
        JobSqlite.RequireColumns(connection, null, "ProjectTemplatePrice", "Key", "Value");
        JobSqlite.RequireColumns(connection, null, "ItemTemplate", "Id");
        JobSqlite.RequireColumns(connection, null, "ItemTemplateBag", "TemplateId", "PropertyKey", "Value");
    }

    private static void EnsureLinearDefault(SqliteConnection connection)
    {
        using var transaction = connection.BeginTransaction();
        connection.Execute(
            """
            INSERT INTO ToolTemplate (Id, Kind, Name, SourceId, IsDefault)
            SELECT @Id, @Kind, @Name, @SourceId, @IsDefault
            WHERE NOT EXISTS (
                SELECT 1 FROM ToolTemplate WHERE Id = @Id
            )
            """,
            new
            {
                Id = ToolTemplate.LinearDefaultId,
                Kind = ToolTemplate.LinearKind,
                Name = ToolTemplate.LinearName,
                SourceId = "",
                IsDefault = 1
            },
            transaction);
        var empty = Pack(new ScaffoldBag());
        foreach (var seed in Seeds())
        {
            connection.Execute(
                """
                INSERT INTO ToolBag (ToolId, PropertyKey, Value)
                SELECT @ToolId, @PropertyKey, @Value
                WHERE NOT EXISTS (
                    SELECT 1 FROM ToolBag
                    WHERE ToolId = @ToolId AND PropertyKey = @PropertyKey
                )
                """,
                new
                {
                    ToolId = ToolTemplate.LinearDefaultId,
                    PropertyKey = seed.Key,
                    Value = empty
                },
                transaction);
        }

        transaction.Commit();
    }

    private static void RequireDefaultStore(SqliteConnection connection)
    {
        var defaultStore = AppStore.DefaultPath();
        var rows = connection.Query<Store>(
            "SELECT Path, IsDefault, SortOrder FROM Store").ToList();
        var existing = rows.FirstOrDefault(row => AppStore.SamePath(row.Path, defaultStore));
        if (existing is null)
            throw new InvalidOperationException("Store is missing.");

        Directory.CreateDirectory(existing.Path);
        connection.Execute(
            """
            UPDATE Store
            SET IsDefault = CASE WHEN Path = @Path THEN 1 ELSE 0 END
            """,
            new { Path = existing.Path });
    }
}
