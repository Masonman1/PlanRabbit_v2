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

    internal SqliteConnection Open()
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
        return connection;
    }

    private static void RequireCatalog(SqliteConnection connection)
    {
        RequireColumns(connection, null, "PropertyKey", "Key", "Label", "ValueType", "Unit");
        RequireColumns(connection, null, "Definition", "Key", "Kind", "Expression");
        RequireColumns(connection, null, "Preference", "Key", "Value");
        RequireColumns(connection, null, "Store", "Path", "IsDefault", "SortOrder");
        RequireColumns(connection, null, "ToolTemplate", "Id", "Kind", "Name", "SourceId", "IsDefault");
        RequireColumns(connection, null, "ToolBag", "ToolId", "PropertyKey", "Value");
        RequireColumns(connection, null, "ProjectTemplate", "Key", "Value");
        RequireColumns(connection, null, "ProjectTemplatePrice", "Key", "Value");
        RequireColumns(connection, null, "ItemTemplate", "Id");
        RequireColumns(connection, null, "ItemTemplateBag", "TemplateId", "PropertyKey", "Value");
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
