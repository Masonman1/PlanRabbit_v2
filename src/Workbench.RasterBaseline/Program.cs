using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using PDFtoImage;
using SkiaSharp;

namespace Workbench.RasterBaseline;

static class Program
{
    private const int Dpi = 200;

    private const string PdfPath = @"C:\Users\jfcla\W Waterproofing LLC\Project Management - Documents\00 - Proposals\Novel University Hill Parking Deck\20908 - NOVEL University Hill Multifamily PD 2025.03.19.pdf";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public static int Main()
    {
        var outputDirectory = Path.Combine(Path.GetTempPath(), "planrabbit-raster-baseline");
        var logPath = Path.Combine(RepoRoot(), ".ai", "baseline-timing.log");
        Directory.CreateDirectory(outputDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
        File.WriteAllText(logPath, string.Empty, Utf8);

        var wall = Stopwatch.StartNew();
        using var pdf = File.OpenRead(PdfPath);
        var pageCount = Conversion.GetPageCount(pdf, leaveOpen: true, password: null);
        Log(logPath, "baseline start " + MemoryText() + " pages=" + pageCount.ToString(CultureInfo.InvariantCulture) + " output=" + outputDirectory);

        var colorMap = SequentialPack.ColorMap();
        long rasterSum = 0;
        long packSum = 0;
        long writeSum = 0;
        for (var page = 0; page < pageCount; page++)
        {
            var size = Conversion.GetPageSize(pdf, page, leaveOpen: true, password: null);
            var pixelWidth = DevicePixels(size.Width);
            var pixelHeight = DevicePixels(size.Height);
            var options = new RenderOptions(
                Dpi: Dpi,
                Width: pixelWidth,
                Height: pixelHeight,
                WithAnnotations: true,
                BackgroundColor: SKColors.White,
                UseTiling: false);

            var rasterStarted = Stopwatch.GetTimestamp();
            using var bitmap = Conversion.ToImage(pdf, page, leaveOpen: true, password: null, options: options);
            var rasterMs = ElapsedMilliseconds(rasterStarted);
            if (bitmap.Width != pixelWidth || bitmap.Height != pixelHeight)
                throw new InvalidOperationException("Raster size does not match the page size at 200 DPI.");

            var packStarted = Stopwatch.GetTimestamp();
            var packed = SequentialPack.Pack(bitmap);
            var packMs = ElapsedMilliseconds(packStarted);

            var tiffPath = Path.Combine(outputDirectory, "page-" + page.ToString("000", CultureInfo.InvariantCulture) + ".tif");
            var writeStarted = Stopwatch.GetTimestamp();
            PaletteTiff.Write(tiffPath, bitmap.Width, bitmap.Height, packed, colorMap);
            var writeMs = ElapsedMilliseconds(writeStarted);
            PaletteTiff.Check(tiffPath, bitmap.Width, bitmap.Height, packed.Length);

            rasterSum += rasterMs;
            packSum += packMs;
            writeSum += writeMs;
            Log(
                logPath,
                "baseline page="
                + page.ToString(CultureInfo.InvariantCulture)
                + " raster-ms="
                + rasterMs.ToString(CultureInfo.InvariantCulture)
                + " pack-ms="
                + packMs.ToString(CultureInfo.InvariantCulture)
                + " pure-write-ms="
                + writeMs.ToString(CultureInfo.InvariantCulture)
                + " bytes="
                + packed.Length.ToString(CultureInfo.InvariantCulture)
                + " width="
                + bitmap.Width.ToString(CultureInfo.InvariantCulture)
                + " height="
                + bitmap.Height.ToString(CultureInfo.InvariantCulture)
                + " "
                + MemoryText());
        }

        wall.Stop();
        Log(
            logPath,
            "baseline total wall-ms="
            + wall.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture)
            + " raster-ms="
            + rasterSum.ToString(CultureInfo.InvariantCulture)
            + " pack-ms="
            + packSum.ToString(CultureInfo.InvariantCulture)
            + " pure-write-ms="
            + writeSum.ToString(CultureInfo.InvariantCulture)
            + " pages="
            + pageCount.ToString(CultureInfo.InvariantCulture)
            + " "
            + MemoryText());
        return 0;
    }

    private static int DevicePixels(double points)
    {
        if (points <= 0)
            throw new InvalidDataException("PDF page size is not positive.");

        var pixels = (int)Math.Round(points * Dpi / 72d, MidpointRounding.AwayFromZero);
        return Math.Max(1, pixels);
    }

    private static long ElapsedMilliseconds(long startedAt)
    {
        return (long)Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
    }

    private static void Log(string path, string line)
    {
        Console.WriteLine(line);
        File.AppendAllText(path, line + "\n", Utf8);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(Environment.CurrentDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")))
                return dir.FullName;

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("AGENTS.md was not found.");
    }

    private static string MemoryText()
    {
        using var process = Process.GetCurrentProcess();
        process.Refresh();
        return "peakWorkingSet="
            + process.PeakWorkingSet64.ToString(CultureInfo.InvariantCulture)
            + " availablePhys="
            + AvailablePhysicalBytes().ToString(CultureInfo.InvariantCulture)
            + " workingSet="
            + process.WorkingSet64.ToString(CultureInfo.InvariantCulture);
    }

    private static long AvailablePhysicalBytes()
    {
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref status))
            return 0;

        return (long)status.AvailablePhys;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailablePhys;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
