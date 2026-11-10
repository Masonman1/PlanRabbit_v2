using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public sealed class PageOverlayRow
{
    public string Id { get; init; } = "";

    public string HostPageId { get; init; } = "";

    public string SourcePageId { get; init; } = "";

    public string Color { get; init; } = "";

    public string SourcePath { get; init; } = "";

    public double? OverlayX1 { get; init; }

    public double? OverlayY1 { get; init; }

    public double? SheetX1 { get; init; }

    public double? SheetY1 { get; init; }

    public double? OverlayX2 { get; init; }

    public double? OverlayY2 { get; init; }

    public double? SheetX2 { get; init; }

    public double? SheetY2 { get; init; }

    public string Mode { get; init; } = PageOverlay.MoveMode;

    public double Angle { get; init; }

    public bool Visible { get; init; } = true;

    public string SourceTitle { get; init; } = "";

    public bool Locked =>
        OverlayX1 is not null
        && OverlayY1 is not null
        && SheetX1 is not null
        && SheetY1 is not null
        && OverlayX2 is not null
        && OverlayY2 is not null
        && SheetX2 is not null
        && SheetY2 is not null;
}

public sealed class PageOverlay
{
    public const string MoveMode = "Move";

    public const string UniformMode = "Uniform";

    public const string AlignMode = "Align";

    public const string StretchMode = "Stretch";

    private static readonly Regex ColorText = new("^#[0-9A-Fa-f]{6}$", RegexOptions.CultureInvariant);

    public IReadOnlyList<PageOverlayRow> Listed()
    {
        return Read();
    }

    private IReadOnlyList<PageOverlayRow> Read()
    {
        if (!JobStore.IsOpen || string.IsNullOrEmpty(JobStore.OpenFolder))
            return Array.Empty<PageOverlayRow>();

        var folder = JobStore.OpenFolder;
        if (!JobStore.IsComplete(folder))
            return Array.Empty<PageOverlayRow>();

        using var connection = Open(folder);
        using var transaction = connection.BeginTransaction();
        RequireOverlay(connection, transaction);
        var records = connection.Query<OverlayRecord>(
            """
            SELECT o.Id,
                   o.HostPageId,
                   o.SourcePageId,
                   o.Color,
                   IFNULL(p.FilePath, '') AS FilePath,
                   IFNULL(p.Title, '') AS Title,
                   o.OverlayX1,
                   o.OverlayY1,
                   o.SheetX1,
                   o.SheetY1,
                   o.OverlayX2,
                   o.OverlayY2,
                   o.SheetX2,
                   o.SheetY2,
                   o.Mode,
                   o.Angle,
                   o.Visible
            FROM PageOverlay o
            LEFT JOIN Page p ON p.Id = o.SourcePageId
            ORDER BY o.rowid
            """,
            transaction: transaction).AsList();
        transaction.Commit();
        var rows = new List<PageOverlayRow>(records.Count);
        foreach (var record in records)
            rows.Add(ToRow(record));

        return rows;
    }

    public void Place(string? hostPageId, string? sourcePageId, string? color)
    {
        var host = RequiredPage(hostPageId);
        var source = RequiredPage(sourcePageId);
        if (string.Equals(host, source, StringComparison.Ordinal))
            throw new ArgumentException("The overlay page is the sheet being overlaid.");

        var storedColor = RequiredColor(color);
        using var connection = OpenJob();
        using var transaction = connection.BeginTransaction();
        RequireOverlay(connection, transaction);
        if (!PagesStored(connection, transaction, host, source))
            throw new InvalidOperationException("Page is not stored.");

        connection.Execute(
            """
            INSERT INTO PageOverlay (
                Id, HostPageId, SourcePageId, Color,
                OverlayX1, OverlayY1, SheetX1, SheetY1,
                OverlayX2, OverlayY2, SheetX2, SheetY2,
                Mode, Angle, Visible)
            VALUES (
                @Id, @HostPageId, @SourcePageId, @Color,
                NULL, NULL, NULL, NULL,
                NULL, NULL, NULL, NULL,
                @Mode, @Angle, @Visible)
            """,
            new
            {
                Id = Guid.NewGuid().ToString("D"),
                HostPageId = host,
                SourcePageId = source,
                Color = storedColor,
                Mode = MoveMode,
                Angle = 0,
                Visible = 1
            },
            transaction);
        transaction.Commit();
    }

    public void Lock(
        string? id,
        double overlayX1,
        double overlayY1,
        double sheetX1,
        double sheetY1,
        double overlayX2,
        double overlayY2,
        double sheetX2,
        double sheetY2,
        string? mode,
        double angle)
    {
        var overlayId = RequiredPage(id);
        var storedMode = RequiredMode(mode);
        var storedAngle = RequiredAngle(angle);
        RequireFinite(overlayX1, overlayY1, sheetX1, sheetY1, overlayX2, overlayY2, sheetX2, sheetY2);
        using var connection = OpenJob();
        using var transaction = connection.BeginTransaction();
        RequireOverlay(connection, transaction);
        var updated = connection.Execute(
            """
            UPDATE PageOverlay
            SET OverlayX1 = @overlayX1,
                OverlayY1 = @overlayY1,
                SheetX1 = @sheetX1,
                SheetY1 = @sheetY1,
                OverlayX2 = @overlayX2,
                OverlayY2 = @overlayY2,
                SheetX2 = @sheetX2,
                SheetY2 = @sheetY2,
                Mode = @storedMode,
                Angle = @storedAngle
            WHERE Id = @overlayId
            """,
            new
            {
                overlayId,
                overlayX1,
                overlayY1,
                sheetX1,
                sheetY1,
                overlayX2,
                overlayY2,
                sheetX2,
                sheetY2,
                storedMode,
                storedAngle
            },
            transaction);
        if (updated != 1)
            throw new InvalidOperationException("Overlay is not stored.");

        transaction.Commit();
    }

    public void SetColor(string? id, string? color)
    {
        var overlayId = RequiredPage(id);
        var storedColor = RequiredColor(color);
        using var connection = OpenJob();
        using var transaction = connection.BeginTransaction();
        RequireOverlay(connection, transaction);
        var updated = connection.Execute(
            """
            UPDATE PageOverlay
            SET Color = @storedColor
            WHERE Id = @overlayId
            """,
            new { overlayId, storedColor },
            transaction);
        if (updated != 1)
            throw new InvalidOperationException("Overlay is not stored.");

        transaction.Commit();
    }

    public void SetVisible(string? id, bool visible)
    {
        var overlayId = RequiredPage(id);
        using var connection = OpenJob();
        using var transaction = connection.BeginTransaction();
        RequireOverlay(connection, transaction);
        var updated = connection.Execute(
            """
            UPDATE PageOverlay
            SET Visible = @storedVisible
            WHERE Id = @overlayId
            """,
            new { overlayId, storedVisible = visible ? 1 : 0 },
            transaction);
        if (updated != 1)
            throw new InvalidOperationException("Overlay is not stored.");

        transaction.Commit();
    }

    public void Delete(string id)
    {
        var overlayId = RequiredPage(id);
        using var connection = OpenJob();
        using var transaction = connection.BeginTransaction();
        RequireOverlay(connection, transaction);
        var deleted = connection.Execute(
            """
            DELETE FROM PageOverlay
            WHERE Id = @overlayId
            """,
            new { overlayId },
            transaction);
        if (deleted != 1)
            throw new InvalidOperationException("Overlay is not stored.");

        transaction.Commit();
    }

    private static bool PagesStored(SqliteConnection connection, SqliteTransaction transaction, string host, string source)
    {
        RequireColumns(
            connection,
            transaction,
            "Page",
            "Id",
            "SortOrder",
            "Title",
            "FilePath",
            "Dpi",
            "SourcePath",
            "SourcePageIndex",
            "PixelWidth",
            "PixelHeight",
            "Photometric",
            "Rotation",
            "WidthInches",
            "HeightInches",
            "LevelDegrees");

        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM Page WHERE Id = @host OR Id = @source",
            new { host, source },
            transaction);
        return count == 2;
    }

    private static void RequireOverlay(SqliteConnection connection, SqliteTransaction transaction)
    {
        RequireColumns(
            connection,
            transaction,
            "PageOverlay",
            "Id",
            "HostPageId",
            "SourcePageId",
            "Color",
            "OverlayX1",
            "OverlayY1",
            "SheetX1",
            "SheetY1",
            "OverlayX2",
            "OverlayY2",
            "SheetX2",
            "SheetY2",
            "Mode",
            "Angle",
            "Visible");
    }

    private static void RequireColumns(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string table,
        params string[] columns)
    {
        if (!JobSqlite.TableExists(connection, transaction, table))
            throw new InvalidOperationException(table + " is missing.");

        foreach (var column in columns)
        {
            var present = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM pragma_table_info('" + table + "') WHERE name = '" + column + "'",
                transaction: transaction);
            if (present == 0)
                throw new InvalidOperationException(table + " is missing " + column + ".");
        }
    }

    private static PageOverlayRow ToRow(OverlayRecord record)
    {
        return new PageOverlayRow
        {
            Id = record.Id ?? "",
            HostPageId = record.HostPageId ?? "",
            SourcePageId = record.SourcePageId ?? "",
            Color = record.Color ?? "",
            SourcePath = Absolute(record.FilePath),
            OverlayX1 = record.OverlayX1,
            OverlayY1 = record.OverlayY1,
            SheetX1 = record.SheetX1,
            SheetY1 = record.SheetY1,
            OverlayX2 = record.OverlayX2,
            OverlayY2 = record.OverlayY2,
            SheetX2 = record.SheetX2,
            SheetY2 = record.SheetY2,
            Mode = NormalizeMode(record.Mode),
            Angle = NormalizeAngle(record.Angle),
            Visible = record.Visible != 0,
            SourceTitle = record.Title ?? ""
        };
    }

    public static string NormalizeMode(string? mode)
    {
        return StoredMode(mode) ?? MoveMode;
    }

    private static string? StoredMode(string? mode)
    {
        if (string.Equals(mode, MoveMode, StringComparison.Ordinal))
            return MoveMode;

        if (string.Equals(mode, UniformMode, StringComparison.Ordinal))
            return UniformMode;

        if (string.Equals(mode, AlignMode, StringComparison.Ordinal))
            return AlignMode;

        if (string.Equals(mode, StretchMode, StringComparison.Ordinal))
            return StretchMode;

        return null;
    }

    public static double NormalizeAngle(double degrees)
    {
        if (!double.IsFinite(degrees))
            return 0;

        var turns = degrees % 360.0;
        if (turns > 180.0)
            turns -= 360.0;
        else if (turns <= -180.0)
            turns += 360.0;

        return turns;
    }

    private static string Absolute(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return "";

        var folder = JobStore.OpenFolder;
        if (string.IsNullOrWhiteSpace(folder))
            return "";

        try
        {
            return Path.IsPathRooted(filePath)
                ? Path.GetFullPath(filePath)
                : Path.GetFullPath(Path.Combine(folder, filePath));
        }
        catch (Exception error) when (error is ArgumentException
            or NotSupportedException
            or PathTooLongException
            or IOException)
        {
            return "";
        }
    }

    private static string RequiredPage(string? pageId)
    {
        if (string.IsNullOrEmpty(pageId))
            throw new ArgumentException("A page is required.");

        return pageId;
    }

    private static string RequiredColor(string? color)
    {
        if (string.IsNullOrWhiteSpace(color) || !ColorText.IsMatch(color))
            throw new ArgumentException("Color is not stored.");

        return color.ToUpperInvariant();
    }

    private static string RequiredMode(string? mode)
    {
        return StoredMode(mode) ?? throw new ArgumentException("Overlay mode is not stored.");
    }

    private static double RequiredAngle(double angle)
    {
        if (!double.IsFinite(angle))
            throw new ArgumentException("Overlay angle is not finite.");

        return NormalizeAngle(angle);
    }

    private static void RequireFinite(params double[] values)
    {
        foreach (var value in values)
        {
            if (!double.IsFinite(value))
                throw new ArgumentException("Overlay point is not finite.");
        }
    }

    private static SqliteConnection OpenJob()
    {
        if (!JobStore.IsOpen || string.IsNullOrEmpty(JobStore.OpenFolder))
            throw new InvalidOperationException("A job is not open.");

        var folder = JobStore.OpenFolder;
        if (!JobStore.IsComplete(folder))
            throw new ArgumentException("Incomplete job folder is refused.");

        return Open(folder);
    }

    private static SqliteConnection Open(string folder)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(folder, "project.sqlite"),
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 1
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    private sealed class OverlayRecord
    {
        public string Id { get; set; } = "";

        public string HostPageId { get; set; } = "";

        public string SourcePageId { get; set; } = "";

        public string Color { get; set; } = "";

        public string FilePath { get; set; } = "";

        public double? OverlayX1 { get; set; }

        public double? OverlayY1 { get; set; }

        public double? SheetX1 { get; set; }

        public double? SheetY1 { get; set; }

        public double? OverlayX2 { get; set; }

        public double? OverlayY2 { get; set; }

        public double? SheetX2 { get; set; }

        public double? SheetY2 { get; set; }

        public string Mode { get; set; } = "";

        public double Angle { get; set; }

        public string Title { get; set; } = "";

        public long Visible { get; set; }
    }
}
