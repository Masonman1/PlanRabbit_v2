using Dapper;
using Microsoft.Data.Sqlite;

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
        return Path.Combine(root, "CSI Suite", "Plan Workbench", "catalog.sqlite");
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
    }
}
