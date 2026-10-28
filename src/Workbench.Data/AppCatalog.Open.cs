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

        var documents = AppStore.DocumentsPath();
        Directory.CreateDirectory(documents);
        var rows = connection.Query<Store>(
            "SELECT Path, IsDefault, SortOrder FROM Store").ToList();
        var existing = rows.FirstOrDefault(row => AppStore.SamePath(row.Path, documents));
        var path = existing is null ? documents : existing.Path;
        if (existing is null)
        {
            connection.Execute(
                """
                INSERT INTO Store (Path, IsDefault, SortOrder)
                VALUES (@Path, 1, 0)
                """,
                new { Path = documents });
        }

        connection.Execute(
            """
            UPDATE Store
            SET IsDefault = CASE WHEN Path = @Path THEN 1 ELSE 0 END
            """,
            new { Path = path });
    }
}
