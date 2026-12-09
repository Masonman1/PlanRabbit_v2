using System.Diagnostics;
using System.Globalization;
using PDFtoImage;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SkiaSharp;

namespace Workbench.Data;

public static partial class Ingest
{
    private const int Dpi = 200;
    private const int TileEdge = 4000;
    private const double PointsPerInch = 72;
    private static readonly object TiffNames = new();

    private readonly record struct WrittenPage(
        string Photometric,
        long OpenMilliseconds,
        long RasterMilliseconds,
        long BitmapMilliseconds,
        long TiffMilliseconds);

    private static WrittenPage WritePage(
        Stream pdf,
        SourcePage sourcePage,
        string tiffPath,
        int pageIndex,
        long openStarted,
        Action<string>? log)
    {
        long openMs = 0;
        int pixelWidth;
        int pixelHeight;
        RenderOptions options;
        try
        {
            pixelWidth = DevicePixels(sourcePage.WidthPoints);
            pixelHeight = DevicePixels(sourcePage.HeightPoints);
            options = new RenderOptions(
                Dpi: Dpi,
                Width: pixelWidth,
                Height: pixelHeight,
                WithAnnotations: true,
                Rotation: PdfRotation.Rotate0,
                BackgroundColor: SKColors.White,
                UseTiling: pixelWidth > TileEdge || pixelHeight > TileEdge);
        }
        finally
        {
            openMs = IngestElapsedMilliseconds(openStarted);
            LogIngestTiming("open-page", FormatIngestPage(openMs, pageIndex), log);
        }

        long rasterMs = 0;
        var rasterStarted = Stopwatch.GetTimestamp();
        SKBitmap bitmap;
        try
        {
#pragma warning disable CA1416
            bitmap = Conversion.ToImage(pdf, sourcePage.Number - 1, leaveOpen: true, password: null, options: options);
#pragma warning restore CA1416
        }
        finally
        {
            rasterMs = IngestElapsedMilliseconds(rasterStarted);
            LogIngestTiming("raster", FormatIngestPage(rasterMs, pageIndex), log);
        }

        using (bitmap)
        {
            if (bitmap.Width != pixelWidth || bitmap.Height != pixelHeight)
                throw new InvalidOperationException("Raster size does not match the page size at 200 DPI.");

            long bitmapMs = 0;
            var bitmapStarted = Stopwatch.GetTimestamp();
            Image<Rgba32> image;
            try
            {
                image = FlattenOnWhite(bitmap);
            }
            finally
            {
                bitmapMs = IngestElapsedMilliseconds(bitmapStarted);
                LogIngestTiming("bitmap", FormatIngestPage(bitmapMs, pageIndex), log);
            }

            using (image)
            {
                long tiffMs = 0;
                var tiffStarted = Stopwatch.GetTimestamp();
                string photometric;
                try
                {
                    photometric = ChoosePhotometric(out var quantizer);
                    SaveTiff(image, tiffPath, quantizer, pageIndex, log);
                }
                finally
                {
                    tiffMs = IngestElapsedMilliseconds(tiffStarted);
                    LogIngestTiming("tiff", FormatIngestPage(tiffMs, pageIndex), log);
                }

                return new WrittenPage(photometric, openMs, rasterMs, bitmapMs, tiffMs);
            }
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
        if (!string.Equals(photometric, "Palette", StringComparison.Ordinal))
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
            pixelWidth / (double)Dpi,
            pixelHeight / (double)Dpi);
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
}
