using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    private readonly string _databasePath;

    public GeometryStore(string databasePath)
    {
        _databasePath = databasePath;
    }

    public IReadOnlyList<GeometrySection> LoadPage(string pageId)
    {
        using var connection = Open();
        var ids = connection.Query<long>(
            "SELECT Id FROM GeometrySection WHERE PageId = @pageId ORDER BY Id",
            new { pageId });

        var sections = new List<GeometrySection>();
        foreach (var id in ids)
            sections.Add(ReadSection(connection, id));

        return sections;
    }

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
        EnsureSchema(connection);
        return connection;
    }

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

    private static GeometrySection ReadSection(SqliteConnection connection, long id)
    {
        var row = connection.QuerySingle<SectionRow>(
            "SELECT PageId, Length FROM GeometrySection WHERE Id = @id",
            new { id });
        var section = new GeometrySection
        {
            PageId = row.PageId,
            Length = row.Length
        };

        var points = connection.Query<PointRow>(
            "SELECT X, Y FROM GeometryPoint WHERE SectionId = @id ORDER BY Ordinal",
            new { id });
        foreach (var point in points)
            section.Points.Add(new GeometryPoint(point.X, point.Y));

        var flags = connection.Query<int>(
            "SELECT Flag FROM GeometryEdgeFlag WHERE SectionId = @id ORDER BY Ordinal",
            new { id });
        foreach (var flag in flags)
            section.EdgeFlags.Add(flag != 0);

        return section;
    }

    private sealed class SectionRow
    {
        public string PageId { get; set; } = "";

        public double Length { get; set; }
    }

    private sealed class PointRow
    {
        public double X { get; set; }

        public double Y { get; set; }
    }
}
