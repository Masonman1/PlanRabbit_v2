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

        var logGate = new object();
        var wall = Stopwatch.StartNew();
        int pageCount;
        using (var pdf = File.OpenRead(PdfPath))
            pageCount = Conversion.GetPageCount(pdf, leaveOpen: true, password: null);

        Log(logPath, logGate, "baseline start " + MemoryText() + " pages=" + pageCount.ToString(CultureInfo.InvariantCulture) + " output=" + outputDirectory);

        var colorMap = SequentialPack.ColorMap();
        var degree = Environment.ProcessorCount - 1;
        if (degree < 1)
            degree = 1;

        using var ready = new Barrier(degree + 1);
        var dispatchStarted = Stopwatch.GetTimestamp();
        var tasks = new Task<StageTotals>[degree];
        for (var worker = 0; worker < degree; worker++)
        {
            var workerIndex = worker;
            tasks[worker] = Task.Run(() =>
            {
                ready.SignalAndWait();
                return RunWorker(workerIndex, degree, pageCount, colorMap, outputDirectory, logPath, logGate);
            });
        }

        ready.SignalAndWait();
        var dispatchMs = ElapsedMilliseconds(dispatchStarted);
        Log(
            logPath,
            logGate,
            "baseline dispatch workers="
            + degree.ToString(CultureInfo.InvariantCulture)
            + " dispatch-ms="
            + dispatchMs.ToString(CultureInfo.InvariantCulture)
            + " "
            + MemoryText());

        var joinStarted = Stopwatch.GetTimestamp();
        var totals = Task.WhenAll(tasks).GetAwaiter().GetResult();
        var joinMs = ElapsedMilliseconds(joinStarted);
        Log(
            logPath,
            logGate,
            "baseline join join-ms="
            + joinMs.ToString(CultureInfo.InvariantCulture)
            + " "
            + MemoryText());

        long rasterSum = 0;
        long packSum = 0;
        long writeSum = 0;
        long pageWorkSum = 0;
        for (var index = 0; index < totals.Length; index++)
        {
            rasterSum += totals[index].RasterMs;
            packSum += totals[index].PackMs;
            writeSum += totals[index].WriteMs;
            pageWorkSum += totals[index].PageWorkMs;
        }

        wall.Stop();
        Log(
            logPath,
            logGate,
            "baseline total wall-ms="
            + wall.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture)
            + " raster-ms="
            + rasterSum.ToString(CultureInfo.InvariantCulture)
            + " pack-ms="
            + packSum.ToString(CultureInfo.InvariantCulture)
            + " pure-write-ms="
            + writeSum.ToString(CultureInfo.InvariantCulture)
            + " page-work-ms="
            + pageWorkSum.ToString(CultureInfo.InvariantCulture)
            + " dispatch-ms="
            + dispatchMs.ToString(CultureInfo.InvariantCulture)
            + " join-ms="
            + joinMs.ToString(CultureInfo.InvariantCulture)
            + " workers="
            + degree.ToString(CultureInfo.InvariantCulture)
            + " pages="
            + pageCount.ToString(CultureInfo.InvariantCulture)
            + " "
            + MemoryText());
        return 0;
    }

    private static StageTotals RunWorker(
        int worker,
        int degree,
        int pageCount,
        ushort[] colorMap,
        string outputDirectory,
        string logPath,
        object logGate)
    {
        var totals = new StageTotals();
        using var pdf = File.OpenRead(PdfPath);
        for (var page = worker; page < pageCount; page += degree)
        {
            var workStarted = Stopwatch.GetTimestamp();
            var size = Conversion.GetPageSize(pdf, page, leaveOpen: true, password: null);
            var pixelWidth = DevicePixels(size.Width);
            var pixelHeight = DevicePixels(size.Height);
            var options = new RenderOptions(
                Dpi: Dpi,
                Width: pixelWidth,
                Height: pixelHeight,
                WithAnnotations: true,
                AntiAliasing: PdfAntiAliasing.None,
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
            var pageWorkMs = ElapsedMilliseconds(workStarted);

            totals.RasterMs += rasterMs;
            totals.PackMs += packMs;
            totals.WriteMs += writeMs;
            totals.PageWorkMs += pageWorkMs;
            Log(
                logPath,
                logGate,
                "baseline page="
                + page.ToString(CultureInfo.InvariantCulture)
                + " raster-ms="
                + rasterMs.ToString(CultureInfo.InvariantCulture)
                + " pack-ms="
                + packMs.ToString(CultureInfo.InvariantCulture)
                + " pure-write-ms="
                + writeMs.ToString(CultureInfo.InvariantCulture)
                + " page-work-ms="
                + pageWorkMs.ToString(CultureInfo.InvariantCulture)
                + " bytes="
                + packed.Length.ToString(CultureInfo.InvariantCulture)
                + " width="
                + bitmap.Width.ToString(CultureInfo.InvariantCulture)
                + " height="
                + bitmap.Height.ToString(CultureInfo.InvariantCulture)
                + " "
                + MemoryText());
        }

        return totals;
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

    private static void Log(string path, object gate, string line)
    {
        lock (gate)
        {
            Console.WriteLine(line);
            File.AppendAllText(path, line + "\n", Utf8);
        }
    }

    private struct StageTotals
    {
        public long RasterMs;
        public long PackMs;
        public long WriteMs;
        public long PageWorkMs;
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
