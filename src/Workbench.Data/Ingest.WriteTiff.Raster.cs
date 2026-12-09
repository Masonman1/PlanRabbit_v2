using System.Diagnostics;
using System.Globalization;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SkiaSharp;

namespace Workbench.Data;

public static partial class Ingest
{
    private static readonly object TiffNames = new();

    private readonly record struct WrittenTiff(
        string Photometric,
        long BitmapMilliseconds,
        long TiffMilliseconds);

    private static WrittenTiff WritePageTiff(
        SKBitmap bitmap,
        string tiffPath,
        int pageIndex,
        Action<string>? log)
    {
        using (bitmap)
        {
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

                return new WrittenTiff(photometric, bitmapMs, tiffMs);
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
}
