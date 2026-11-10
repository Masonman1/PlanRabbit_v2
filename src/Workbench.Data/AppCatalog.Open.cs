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
        InsertDefaultStore(connection);
        InsertLinearDefault(connection);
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

    private static void InsertLinearDefault(SqliteConnection connection)
    {
        var count = connection.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM ToolTemplate
            WHERE Id = @Id OR (Kind = @Kind AND IsDefault <> 0)
            """,
            new { Id = ToolTemplate.LinearDefaultId, Kind = ToolTemplate.LinearKind });
        if (count != 0)
            return;

        connection.Execute(
            """
            INSERT INTO ToolTemplate (Id, Kind, Name, SourceId, IsDefault)
            VALUES (@Id, @Kind, @Name, @SourceId, @IsDefault)
            """,
            new ToolTemplate
            {
                Id = ToolTemplate.LinearDefaultId,
                Kind = ToolTemplate.LinearKind,
                Name = ToolTemplate.LinearName,
                SourceId = "",
                IsDefault = 1
            });
    }

    private static void InsertDefaultStore(SqliteConnection connection)
    {
        var defaultStore = AppStore.DefaultPath();
        Directory.CreateDirectory(defaultStore);
        var rows = connection.Query<Store>(
            "SELECT Path, IsDefault, SortOrder FROM Store").ToList();
        var existing = rows.FirstOrDefault(row => AppStore.SamePath(row.Path, defaultStore));
        var path = existing is null ? defaultStore : existing.Path;
        if (existing is null)
        {
            connection.Execute(
                """
                INSERT INTO Store (Path, IsDefault, SortOrder)
                VALUES (@Path, 1, 0)
                """,
                new { Path = defaultStore });
        }

        connection.Execute(
            """
            UPDATE Store
            SET IsDefault = CASE WHEN Path = @Path THEN 1 ELSE 0 END
            """,
            new { Path = path });
    }
}
