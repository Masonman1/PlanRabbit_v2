using Dapper;
using Microsoft.Data.Sqlite;
using SkiaSharp;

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
                new PageStore().ScaleFor(jobPath, row.Value.Id, preset.FeetPerPaperInch, preset.Caption);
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
        using var bitmap = new SKBitmap(pixelWidth, pixelHeight, SKColorType.Bgra8888, SKAlphaType.Opaque);
        bitmap.Erase(SKColors.White);
        var packed = SequentialPack.Pack(bitmap);
        PaletteTiff.Write(tiffPath, pixelWidth, pixelHeight, packed, SequentialPack.ColorMap());
        PaletteSidecar.Write(tiffPath);
        PaletteTiff.Check(tiffPath, pixelWidth, pixelHeight, packed.Length);

        return new PageRow(
            Guid.NewGuid().ToString("D"),
            title,
            RelativeToJob(jobPath, tiffPath),
            "",
            0,
            pixelWidth,
            pixelHeight,
            "Palette",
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

    private static void RemoveBlankPage(string jobPath, string pageId)
    {
        try
        {
            using var connection = JobSqlite.Open(jobPath, SqliteOpenMode.ReadWriteCreate);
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
}
