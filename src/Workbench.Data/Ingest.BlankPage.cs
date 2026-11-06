using Dapper;
using Microsoft.Data.Sqlite;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Workbench.Data;

public static partial class Ingest
{
    public readonly record struct BlankScale(double FeetPerPaperInch, string Caption);

    public static void BlankPage(string jobPath, string? name, double widthInches, double heightInches, BlankScale? scale)
    {
        if (string.IsNullOrWhiteSpace(jobPath))
            throw new ArgumentException("Job path is blank.");

        jobPath = Path.GetFullPath(jobPath);
        if (!JobStore.CanOpen(jobPath))
            throw new ArgumentException("Incomplete job folder is refused.");

        if (scale is BlankScale chosen && (!double.IsFinite(chosen.FeetPerPaperInch) || chosen.FeetPerPaperInch <= 0 || chosen.Caption is null))
            throw new ArgumentException("Scale rate must be finite and greater than zero.");

        var pixelWidth = BlankPixels(widthInches);
        var pixelHeight = BlankPixels(heightInches);
        var title = string.IsNullOrWhiteSpace(name) ? "New Page" : name.Trim();
        var createdTiffs = new List<string>();
        PageRow? row = null;
        var pageStored = false;
        try
        {
            row = WriteBlankTiff(jobPath, title, pixelWidth, pixelHeight, createdTiffs);
            InsertPages(jobPath, new List<PageRow> { row.Value });
            pageStored = true;
            if (scale is BlankScale preset)
                InsertBlankScale(jobPath, row.Value.Id, preset);
        }
        catch
        {
            if (pageStored && row is PageRow stored)
                RemoveBlankPage(jobPath, stored.Id);

            RemoveRawPalettes(createdTiffs);
            DeleteCreated(createdTiffs);
            throw;
        }
    }

    private static PageRow WriteBlankTiff(
        string jobPath,
        string title,
        int pixelWidth,
        int pixelHeight,
        List<string> createdTiffs)
    {
        var tiffPath = TiffPath(Path.Combine(jobPath, "pages"), FileNameSanitizer.Sanitize(title));
        createdTiffs.Add(tiffPath);
        string photometric;
        using (var image = new Image<Rgba32>(pixelWidth, pixelHeight, new Rgba32(255, 255, 255, 255)))
        {
            photometric = ChoosePhotometric(image, out var quantizer);
            SaveTiff(image, tiffPath, photometric, quantizer);
        }

        return new PageRow(
            Guid.NewGuid().ToString("D"),
            title,
            RelativeToJob(jobPath, tiffPath),
            "",
            0,
            pixelWidth,
            pixelHeight,
            photometric,
            0,
            pixelWidth / (double)Dpi,
            pixelHeight / (double)Dpi);
    }

    private static int BlankPixels(double inches)
    {
        if (!double.IsFinite(inches) || inches <= 0)
            throw new ArgumentException("Width and height must be finite and greater than zero.");

        var rounded = Math.Round(inches * Dpi, MidpointRounding.AwayFromZero);
        if (!double.IsFinite(rounded) || rounded > int.MaxValue)
            throw new ArgumentException("Width and height must be finite and greater than zero.");

        if (rounded < 1)
            return 1;

        return (int)rounded;
    }

    private static void InsertBlankScale(string jobPath, string pageId, BlankScale scale)
    {
        using var connection = OpenJob(jobPath);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS PageScale (
                PageId TEXT NOT NULL PRIMARY KEY,
                FeetPerPaperInch REAL NOT NULL,
                Caption TEXT NOT NULL,
                FOREIGN KEY (PageId) REFERENCES Page (Id)
            )
            """);
        connection.Execute(
            """
            INSERT INTO PageScale (PageId, FeetPerPaperInch, Caption)
            VALUES (@PageId, @FeetPerPaperInch, @Caption)
            """,
            new
            {
                PageId = pageId,
                scale.FeetPerPaperInch,
                Caption = scale.Caption
            });
    }

    private static void RemoveBlankPage(string jobPath, string pageId)
    {
        try
        {
            using var connection = OpenJob(jobPath);
            try
            {
                connection.Execute("DELETE FROM PageScale WHERE PageId = @Id", new { Id = pageId });
            }
            catch (SqliteException)
            {
            }

            connection.Execute("DELETE FROM Page WHERE Id = @Id", new { Id = pageId });
        }
        catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException)
        {
        }
    }

    private static SqliteConnection OpenJob(string jobPath)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(jobPath, "project.sqlite"),
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 1
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }
}
