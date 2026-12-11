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
        try
        {
            SqliteWal.Apply(connection);
        }
        catch
        {
            connection.Dispose();
            throw;
        }

        EnsureFormColumns(connection);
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
        JobSqlite.RequireColumns(
            connection,
            null,
            "ToolTemplate",
            "Id",
            "Kind",
            "IsDefault",
            "FormGridWidth",
            "FormGridHeight");
        JobSqlite.RequireColumns(connection, null, "ProjectTemplate", "Key", "Value");
        JobSqlite.RequireColumns(connection, null, "ProjectTemplatePrice", "Key", "Value");
    }

    private static void EnsureLinearDefault(SqliteConnection connection)
    {
        using var transaction = connection.BeginTransaction();
        connection.Execute(
            """
            INSERT INTO ToolTemplate (Id, Kind, IsDefault)
            SELECT @Id, @Kind, @IsDefault
            WHERE NOT EXISTS (
                SELECT 1 FROM ToolTemplate WHERE Id = @Id
            )
            """,
            new
            {
                Id = ToolTemplate.LinearDefaultId,
                Kind = ToolTemplate.LinearKind,
                IsDefault = 1
            },
            transaction);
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

        connection.Execute(
            """
            UPDATE Store
            SET IsDefault = CASE WHEN Path = @Path THEN 1 ELSE 0 END
            """,
            new { Path = existing.Path });
    }
}
