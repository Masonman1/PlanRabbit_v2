using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using PDFtoImage;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Tiff;
using SixLabors.ImageSharp.Formats.Tiff.Constants;
using SixLabors.ImageSharp.Metadata;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing.Processors.Quantization;
using SkiaSharp;
using UglyToad.PdfPig;

namespace Workbench.Data;

public static partial class Ingest
{
    private const int Dpi = 200;
    private const int TileEdge = 4000;
    private const int PaletteBucketLimit = 400;
    private const int PaletteColors = 256;
    private const double PointsPerInch = 72;
    private static readonly object TiffNames = new();

    internal static void WriteTiff(
        string jobPath,
        IReadOnlyList<CopiedPlan> plans,
        List<string> createdTiffs,
        Action<string>? onPage)
    {
        var pagesDirectory = Path.Combine(jobPath, "pages");
        var pages = new List<ParallelPage>();
        foreach (var plan in plans)
        {
            var sourcePages = ReadPages(plan.FullPath);
            var stem = FileNameSanitizer.Sanitize(Path.GetFileNameWithoutExtension(plan.FullPath));
            foreach (var sourcePage in sourcePages)
            {
                pages.Add(new ParallelPage(
                    plan.RelativePath,
                    plan.Title,
                    stem,
                    sourcePages.Count,
                    sourcePage));
            }
        }

        if (pages.Count == 0)
            return;

        var rows = WriteParallel(
            jobPath,
            pagesDirectory,
            pages,
            createdTiffs,
            RasterProgress);
        if (rows.Count == 0)
            return;

        InsertPages(jobPath, rows);
    }

    private static List<SourcePage> ReadPages(string pdfPath)
    {
        using var document = PdfDocument.Open(pdfPath);
        if (document.NumberOfPages < 1)
            throw new InvalidDataException("PDF has no pages.");

        var pages = new List<SourcePage>(document.NumberOfPages);
        for (var number = 1; number <= document.NumberOfPages; number++)
        {
            var page = document.GetPage(number);
            pages.Add(new SourcePage(number, page.Width, page.Height));
        }

        return pages;
    }

    private static string WritePage(
        string jobPath,
        string sourcePath,
        SourcePage sourcePage,
        string tiffPath)
    {
        var pixelWidth = DevicePixels(sourcePage.WidthPoints);
        var pixelHeight = DevicePixels(sourcePage.HeightPoints);
        var options = new RenderOptions(
            Dpi: Dpi,
            Width: pixelWidth,
            Height: pixelHeight,
            WithAnnotations: true,
            Rotation: PdfRotation.Rotate0,
            BackgroundColor: SKColors.White,
            UseTiling: pixelWidth > TileEdge || pixelHeight > TileEdge);

        using (var stream = new FileStream(Path.Combine(jobPath, sourcePath), FileMode.Open, FileAccess.Read, FileShare.Read))
#pragma warning disable CA1416
        using (var bitmap = Conversion.ToImage(stream, sourcePage.Number - 1, leaveOpen: true, password: null, options: options))
#pragma warning restore CA1416
        {
            if (bitmap.Width != pixelWidth || bitmap.Height != pixelHeight)
                throw new InvalidOperationException("Raster size does not match the page size at 200 DPI.");

            using var image = FlattenOnWhite(bitmap);
            var photometric = ChoosePhotometric(image, out var quantizer);
            SaveTiff(image, tiffPath, photometric, quantizer);
            return photometric;
        }
    }

    private static PageRow PageRowFor(
        string jobPath,
        string sourcePath,
        SourcePage sourcePage,
        string title,
        string tiffPath,
        string photometric)
    {
        if (!string.Equals(photometric, "RGB", StringComparison.Ordinal)
            && !string.Equals(photometric, "Palette", StringComparison.Ordinal))
            throw new InvalidOperationException("Raster process returned no photometric.");

        var pixelWidth = DevicePixels(sourcePage.WidthPoints);
        var pixelHeight = DevicePixels(sourcePage.HeightPoints);
        return new PageRow(
            Guid.NewGuid().ToString("D"),
            title,
            RelativeToJob(jobPath, tiffPath),
            sourcePath,
            sourcePage.Number,
            pixelWidth,
            pixelHeight,
            photometric,
            0,
            pixelWidth / (double)Dpi,
            pixelHeight / (double)Dpi);
    }

    private static Image<Rgba32> FlattenOnWhite(SKBitmap bitmap)
    {
        using var pixmap = bitmap.PeekPixels();
        if (pixmap.ColorType != SKColorType.Bgra8888)
            throw new InvalidOperationException("Renderer bitmap is not Bgra8888.");

        var premul = pixmap.AlphaType != SKAlphaType.Unpremul;
        var rowBytes = pixmap.RowBytes;
        var width = bitmap.Width;
        var source = new byte[pixmap.GetPixelSpan().Length];
        pixmap.GetPixelSpan().CopyTo(source);
        var image = new Image<Rgba32>(bitmap.Width, bitmap.Height);
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                var offset = y * rowBytes;
                for (var x = 0; x < width; x++)
                {
                    var pixel = offset + (x * 4);
                    var alpha = source[pixel + 3];
                    row[x] = new Rgba32(
                        FlattenChannel(source[pixel + 2], alpha, premul),
                        FlattenChannel(source[pixel + 1], alpha, premul),
                        FlattenChannel(source[pixel], alpha, premul),
                        255);
                }
            }
        });
        return image;
    }

    private static byte FlattenChannel(byte channel, byte alpha, bool premul)
    {
        if (alpha == 255)
            return channel;

        if (premul)
            return (byte)Math.Min(255, channel + (255 - alpha));

        return (byte)((channel * alpha + 255 * (255 - alpha) + 127) / 255);
    }

    private static string ChoosePhotometric(Image<Rgba32> image, out IQuantizer? quantizer)
    {
        var buckets = new HashSet<int>();
        var exact = new List<int>();
        var overflow = false;
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height && !overflow; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < row.Length; x++)
                {
                    var pixel = row[x];
                    var packed = (pixel.R << 16) | (pixel.G << 8) | pixel.B;
                    if (!buckets.Add(packed))
                        continue;

                    if (buckets.Count > PaletteBucketLimit)
                    {
                        overflow = true;
                        break;
                    }

                    exact.Add(packed);
                }
            }
        });

        if (overflow)
        {
            quantizer = null;
            return "RGB";
        }

        var options = new QuantizerOptions
        {
            MaxColors = PaletteColors,
            Dither = null
        };
        if (exact.Count <= PaletteColors)
        {
            var colors = new Color[exact.Count];
            for (var index = 0; index < exact.Count; index++)
            {
                var packed = exact[index];
                colors[index] = Color.FromRgb(
                    (byte)((packed >> 16) & 255),
                    (byte)((packed >> 8) & 255),
                    (byte)(packed & 255));
            }

            quantizer = new PaletteQuantizer(colors, options);
        }
        else
        {
            quantizer = new OctreeQuantizer(options);
        }

        return "Palette";
    }

    private static void SaveTiff(Image<Rgba32> image, string path, string photometric, IQuantizer? quantizer)
    {
        image.Metadata.HorizontalResolution = Dpi;
        image.Metadata.VerticalResolution = Dpi;
        image.Metadata.ResolutionUnits = PixelResolutionUnit.PixelsPerInch;

        TiffEncoder encoder = photometric == "Palette"
            ? new TiffEncoder
            {
                Compression = TiffCompression.Lzw,
                BitsPerPixel = TiffBitsPerPixel.Bit8,
                PhotometricInterpretation = TiffPhotometricInterpretation.PaletteColor,
                Quantizer = quantizer,
                PixelSamplingStrategy = new ExtensivePixelSamplingStrategy()
            }
            : new TiffEncoder
            {
                Compression = TiffCompression.Lzw,
                BitsPerPixel = TiffBitsPerPixel.Bit24,
                PhotometricInterpretation = TiffPhotometricInterpretation.Rgb
            };

        image.Save(path, encoder);
    }

    private static void InsertPages(string jobPath, List<PageRow> rows)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(jobPath, "project.sqlite"),
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 1
        };
        using var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS Page (
                Id TEXT NOT NULL PRIMARY KEY,
                SortOrder INTEGER NOT NULL,
                Title TEXT NOT NULL,
                FilePath TEXT NOT NULL,
                Dpi INTEGER NOT NULL,
                SourcePath TEXT NOT NULL,
                SourcePageIndex INTEGER NOT NULL,
                PixelWidth INTEGER NOT NULL,
                PixelHeight INTEGER NOT NULL,
                Photometric TEXT NOT NULL,
                Rotation INTEGER NOT NULL,
                WidthInches REAL NOT NULL,
                HeightInches REAL NOT NULL,
                LevelDegrees REAL NOT NULL DEFAULT 0
            )
            """);

        using var transaction = connection.BeginTransaction();
        var sort = connection.ExecuteScalar<long>(
            "SELECT COALESCE(MAX(SortOrder), 0) FROM Page",
            transaction: transaction);
        foreach (var row in rows)
        {
            sort++;
            connection.Execute(
                """
                INSERT INTO Page (
                    Id, SortOrder, Title, FilePath, Dpi,
                    SourcePath, SourcePageIndex, PixelWidth, PixelHeight,
                    Photometric, Rotation, WidthInches, HeightInches)
                VALUES (
                    @Id, @SortOrder, @Title, @FilePath, @Dpi,
                    @SourcePath, @SourcePageIndex, @PixelWidth, @PixelHeight,
                    @Photometric, @Rotation, @WidthInches, @HeightInches)
                """,
                new
                {
                    row.Id,
                    SortOrder = sort,
                    row.Title,
                    row.FilePath,
                    Dpi,
                    row.SourcePath,
                    row.SourcePageIndex,
                    row.PixelWidth,
                    row.PixelHeight,
                    row.Photometric,
                    Rotation = 0,
                    row.WidthInches,
                    row.HeightInches
                },
                transaction);
        }

        transaction.Commit();
    }

    private static string TiffPath(string pagesDirectory, string stem)
    {
        var plain = Path.Combine(pagesDirectory, stem + ".tif");
        if (!File.Exists(plain))
            return plain;

        for (var suffix = 2; ; suffix++)
        {
            var path = Path.Combine(
                pagesDirectory,
                stem + "_" + suffix.ToString(CultureInfo.InvariantCulture) + ".tif");
            if (!File.Exists(path))
                return path;
        }
    }

    private static int DevicePixels(double points)
    {
        if (points <= 0)
            throw new InvalidDataException("PDF page size is not positive.");

        var pixels = (int)Math.Round(points * Dpi / PointsPerInch, MidpointRounding.AwayFromZero);
        return Math.Max(1, pixels);
    }

    private readonly record struct SourcePage(int Number, double WidthPoints, double HeightPoints);

    private readonly record struct PageRow(
        string Id,
        string Title,
        string FilePath,
        string SourcePath,
        int SourcePageIndex,
        int PixelWidth,
        int PixelHeight,
        string Photometric,
        int Rotation,
        double WidthInches,
        double HeightInches);
}
