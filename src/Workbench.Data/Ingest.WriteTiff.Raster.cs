using System.Diagnostics;
using System.Globalization;
using PDFtoImage;
using SkiaSharp;

namespace Workbench.Data;

public static partial class Ingest
{
    private const int Dpi = 200;
    private const int TileEdge = 4000;
    private const double PointsPerInch = 72;
    private static readonly object TiffNames = new();

    private readonly record struct TimedPage(
        string Photometric,
        long RenderMs,
        long FlattenMs,
        long QuantizeMs,
        long TiffMs);

    private static TimedPage WritePage(
        Stream pdf,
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

        var render = Stopwatch.StartNew();
#pragma warning disable CA1416
        using var bitmap = Conversion.ToImage(pdf, sourcePage.Number - 1, leaveOpen: true, password: null, options: options);
#pragma warning restore CA1416
        render.Stop();
        if (bitmap.Width != pixelWidth || bitmap.Height != pixelHeight)
            throw new InvalidOperationException("Raster size does not match the page size at 200 DPI.");

        var flatten = Stopwatch.StartNew();
        using var image = FlattenOnWhite(bitmap);
        flatten.Stop();
        var photometric = ChoosePhotometric(image, out var quantizer);
        var timing = SaveTiff(image, tiffPath, photometric, quantizer);
        return new TimedPage(
            photometric,
            render.ElapsedMilliseconds,
            flatten.ElapsedMilliseconds,
            timing.QuantizeMs,
            timing.TiffMs);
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
            0,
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
