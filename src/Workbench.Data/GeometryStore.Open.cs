using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class GeometryStore
{
    private SqliteConnection Open()
    {
        var connection = JobSqlite.Open(
            Path.GetDirectoryName(_databasePath) ?? "",
            SqliteOpenMode.ReadWriteCreate,
            pooling: true,
            defaultTimeout: 30,
            disposeOnOpenFailure: false);
        RequireSchema(connection);
        return connection;
    }
}
