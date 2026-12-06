using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class GeometryStore
{
    internal static void RequireSchema(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS GeometryInstance (
                Id TEXT PRIMARY KEY NOT NULL,
                ToolId TEXT NOT NULL,
                Type TEXT NOT NULL
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS GeometryBag (
                InstanceId TEXT NOT NULL,
                Name TEXT NOT NULL,
                Formula TEXT NOT NULL,
                InputUnits TEXT NOT NULL DEFAULT '',
                Units TEXT NOT NULL,
                Locked INTEGER NOT NULL,
                Input INTEGER NOT NULL,
                AdvancedGroup TEXT NOT NULL DEFAULT '',
                Result TEXT NOT NULL DEFAULT '',
                OrderIndex INTEGER NOT NULL DEFAULT 0,
                DecimalPlaces INTEGER NOT NULL DEFAULT 0,
                Type TEXT NOT NULL DEFAULT 'Number',
                PRIMARY KEY (InstanceId, Name),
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
                Closed INTEGER NOT NULL DEFAULT 0,
                FOREIGN KEY (InstanceId) REFERENCES GeometryInstance(Id) ON DELETE CASCADE,
                FOREIGN KEY (PageId) REFERENCES Page(Id)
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

        JobSqlite.RequireColumns(connection, null, "GeometryInstance", "Id", "ToolId", "Type");
        PropertyNameColumn.UseName(connection, null, "GeometryBag");
        EnsureBagDecimalPlaces(connection, null);
        EnsureBagType(connection, null);
        JobSqlite.RequireColumns(
            connection,
            null,
            "GeometryBag",
            "InstanceId",
            "Name",
            "Formula",
            "InputUnits",
            "Units",
            "Locked",
            "Input",
            "AdvancedGroup",
            "Result",
            "OrderIndex",
            "DecimalPlaces",
            "Type");
        JobSqlite.RequireColumns(connection, null, "GeometrySection", "Id", "InstanceId", "PageId", "Length", "Closed");
        JobSqlite.RequireForeignKeys(connection, null, "GeometrySection", "Page.Id");
        JobSqlite.RequireColumns(connection, null, "GeometryPoint", "SectionId", "Ordinal", "X", "Y");
        JobSqlite.RequireColumns(connection, null, "GeometryEdgeFlag", "SectionId", "Ordinal", "Flag");
    }

    internal static void EnsureBagDecimalPlaces(SqliteConnection connection, SqliteTransaction? transaction)
    {
        if (!JobSqlite.TableExists(connection, transaction, "GeometryBag"))
            return;

        var present = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pragma_table_info('GeometryBag') WHERE name = 'DecimalPlaces'",
            null,
            transaction);
        if (present != 0)
            return;

        connection.Execute(
            "ALTER TABLE GeometryBag ADD COLUMN DecimalPlaces INTEGER NOT NULL DEFAULT 0",
            null,
            transaction);
    }

    internal static void EnsureBagType(SqliteConnection connection, SqliteTransaction? transaction)
    {
        if (!JobSqlite.TableExists(connection, transaction, "GeometryBag"))
            return;

        var present = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pragma_table_info('GeometryBag') WHERE name = 'Type'",
            null,
            transaction);
        if (present != 0)
            return;

        connection.Execute(
            "ALTER TABLE GeometryBag ADD COLUMN Type TEXT NOT NULL DEFAULT '" + AppCatalog.TypeNumber + "'",
            null,
            transaction);
        connection.Execute(
            "UPDATE GeometryBag SET Type = '" + AppCatalog.TypeText + "' WHERE Name = 'Name'",
            null,
            transaction);
    }
}
