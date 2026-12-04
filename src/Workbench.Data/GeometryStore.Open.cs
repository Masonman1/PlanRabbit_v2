using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class GeometryStore
{
    private readonly string _databasePath;

    public GeometryStore(string databasePath)
    {
        _databasePath = databasePath;
    }

    private SqliteConnection Open()
    {
        return JobSqlite.Open(
            Path.GetDirectoryName(_databasePath) ?? "",
            SqliteOpenMode.ReadWriteCreate,
            pooling: true,
            defaultTimeout: 30,
            disposeOnOpenFailure: false);
    }
}
