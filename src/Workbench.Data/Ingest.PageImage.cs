using System.Diagnostics;
using PDFtoImage;
using SkiaSharp;

namespace Workbench.Data;

public static partial class Ingest
{
    private const int Dpi = 200;
    private const int TileEdge = 4000;
    private const double PointsPerInch = 72;

    private readonly record struct RequestedPage(
        SKBitmap Bitmap,
        long OpenMilliseconds,
        long RasterMilliseconds);

    private static RequestedPage RequestPageImage(
        Stream pdf,
        SourcePage sourcePage,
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

        if (bitmap.Width != pixelWidth || bitmap.Height != pixelHeight)
        {
            bitmap.Dispose();
            throw new InvalidOperationException("Raster size does not match the page size at 200 DPI.");
        }

        return new RequestedPage(bitmap, openMs, rasterMs);
    }

    private static int DevicePixels(double points)
    {
        if (points <= 0)
            throw new InvalidDataException("PDF page size is not positive.");

        var pixels = (int)Math.Round(points * Dpi / PointsPerInch, MidpointRounding.AwayFromZero);
        return Math.Max(1, pixels);
    }
}
