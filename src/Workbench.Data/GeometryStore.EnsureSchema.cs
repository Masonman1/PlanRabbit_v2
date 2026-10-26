using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class GeometryStore
{
    private static void EnsureSchema(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS GeometryInstance (
                Id TEXT PRIMARY KEY NOT NULL,
                ToolId TEXT NOT NULL,
                Name TEXT NOT NULL,
                Color TEXT NOT NULL,
                Type TEXT NOT NULL
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS GeometryBag (
                InstanceId TEXT NOT NULL,
                PropertyKey TEXT NOT NULL,
                Value TEXT NOT NULL,
                PRIMARY KEY (InstanceId, PropertyKey),
                FOREIGN KEY (InstanceId) REFERENCES GeometryInstance(Id) ON DELETE CASCADE
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS GeometrySection (
                Id INTEGER PRIMARY KEY,
                InstanceId TEXT NOT NULL,
                PageId TEXT NOT NULL,
                Length REAL NOT NULL,
                FOREIGN KEY (InstanceId) REFERENCES GeometryInstance(Id) ON DELETE CASCADE
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS GeometryPoint (
                SectionId INTEGER NOT NULL,
                Ordinal INTEGER NOT NULL,
                X REAL NOT NULL,
                Y REAL NOT NULL,
                PRIMARY KEY (SectionId, Ordinal),
                FOREIGN KEY (SectionId) REFERENCES GeometrySection(Id) ON DELETE CASCADE
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS GeometryEdgeFlag (
                SectionId INTEGER NOT NULL,
                Ordinal INTEGER NOT NULL,
                Flag INTEGER NOT NULL,
                PRIMARY KEY (SectionId, Ordinal),
                FOREIGN KEY (SectionId) REFERENCES GeometrySection(Id) ON DELETE CASCADE
            )
            """);
    }
}
