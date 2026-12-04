using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class GeometryStore
{
    private static void EnsureInstancePage(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (!JobSqlite.TableExists(connection, transaction, "GeometryInstancePage"))
        {
            connection.Execute(
                """
                CREATE TABLE GeometryInstancePage (
                    InstanceId TEXT NOT NULL,
                    PageId TEXT NOT NULL,
                    Visible INTEGER NOT NULL,
                    PRIMARY KEY (InstanceId, PageId),
                    FOREIGN KEY (InstanceId) REFERENCES GeometryInstance(Id),
                    FOREIGN KEY (PageId) REFERENCES Page(Id)
                )
                """,
                transaction: transaction);
        }

        JobSqlite.RequireForeignKeys(
            connection,
            transaction,
            "GeometryInstancePage",
            "GeometryInstance.Id",
            "Page.Id");
    }
}
