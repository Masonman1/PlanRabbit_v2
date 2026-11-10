using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class GeometryStore
{
    private SqliteConnection Open()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        RequireSchema(connection);
        return connection;
    }
}
