using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SkiaSharp;

namespace Workbench.Data;

public static partial class Ingest
{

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
            byte[] packed;
            try
            {
                packed = SequentialPack.Pack(bitmap);
            }
            finally
            {
                bitmapMs = IngestElapsedMilliseconds(bitmapStarted);
                LogIngestTiming("bitmap", FormatIngestPage(bitmapMs, pageIndex), log);
            }

            long tiffMs = 0;
            var tiffStarted = Stopwatch.GetTimestamp();
            try
            {
                var width = bitmap.Width;
                var height = bitmap.Height;
                PaletteTiff.Write(tiffPath, width, height, packed, SequentialPack.ColorMap());
                PaletteSidecar.Write(tiffPath);
                PaletteTiff.Check(tiffPath, width, height, packed.Length);
            }
            finally
            {
                tiffMs = IngestElapsedMilliseconds(tiffStarted);
                LogIngestTiming("tiff", FormatIngestPage(tiffMs, pageIndex), log);
            }

            return new WrittenTiff("Palette", bitmapMs, tiffMs);
        }
    }

    private static string ReserveTiffPath(string pagesDirectory, string stem)
    {
        using var mutex = new Mutex(false, TiffMutexName(pagesDirectory));
        var held = false;
        try
        {
            try
            {
                mutex.WaitOne();
                held = true;
            }
            catch (AbandonedMutexException)
            {
                held = true;
            }

            var path = TiffPath(pagesDirectory, stem);
            File.WriteAllBytes(path, Array.Empty<byte>());
            return path;
        }
        finally
        {
            if (held)
                mutex.ReleaseMutex();
        }
    }

    private static string TiffMutexName(string pagesDirectory)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(pagesDirectory)));
        return @"Local\PlanRabbit.Tiff." + Convert.ToHexString(hash);
    }

    private static PageRow PageRowFor(
        string jobPath,
        string sourcePath,
        int sourcePageIndex,
        string title,
        string tiffPath,
        int pixelWidth,
        int pixelHeight,
        string photometric)
    {
        if (!string.Equals(photometric, "Palette", StringComparison.Ordinal))
            throw new InvalidOperationException("Raster process returned no photometric.");

        if (pixelWidth < 1 || pixelHeight < 1)
            throw new InvalidOperationException("Raster process failed.");

        return new PageRow(
            Guid.NewGuid().ToString("D"),
            title,
            RelativeToJob(jobPath, tiffPath),
            sourcePath,
            sourcePageIndex,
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
