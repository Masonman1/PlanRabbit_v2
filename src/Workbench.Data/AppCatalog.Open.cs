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
        EnsureSchema(connection);
        return connection;
    }

    private static void EnsureSchema(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS PropertyKey (
                Key TEXT PRIMARY KEY NOT NULL,
                Label TEXT NOT NULL,
                ValueType TEXT NOT NULL,
                Unit TEXT NOT NULL
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS Definition (
                Key TEXT NOT NULL,
                Kind TEXT NOT NULL,
                Expression TEXT NOT NULL,
                PRIMARY KEY (Key, Kind)
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS Preference (
                Key TEXT PRIMARY KEY NOT NULL,
                Value TEXT NOT NULL
            )
            """);
        EnsureStore(connection);
        EnsureTools(connection);
        EnsureProject(connection);
        EnsureItems(connection);
    }

    private static void EnsureTools(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS ToolTemplate (
                Id TEXT PRIMARY KEY NOT NULL,
                Kind TEXT NOT NULL,
                Name TEXT NOT NULL,
                SourceId TEXT NOT NULL,
                IsDefault INTEGER NOT NULL
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS ToolBag (
                ToolId TEXT NOT NULL,
                PropertyKey TEXT NOT NULL,
                Value TEXT NOT NULL,
                PRIMARY KEY (ToolId, PropertyKey)
            )
            """);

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

    private static void EnsureStore(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS Store (
                Path TEXT PRIMARY KEY NOT NULL,
                IsDefault INTEGER NOT NULL,
                SortOrder INTEGER NOT NULL
            )
            """);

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
