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

    private const string WorkerTotalPrefix = "baseline worker-total ";

    private const string PagePrefix = "baseline page=";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public static int Main(string[] args)
    {
        if (args.Length >= 5 && string.Equals(args[0], "worker", StringComparison.Ordinal))
            return Worker(args);

        if (args.Length != 0)
            throw new InvalidOperationException("Baseline arguments are not valid.");

        return Parent();
    }

    private static int Parent()
    {
        var outputDirectory = Path.Combine(Path.GetTempPath(), "planrabbit-raster-baseline");
        var logPath = Path.Combine(RepoRoot(), ".ai", "baseline-timing.log");
        Directory.CreateDirectory(outputDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
        File.WriteAllText(logPath, string.Empty, Utf8);

        var logGate = new object();
        var wall = Stopwatch.StartNew();
        int pageCount;
        int[] pixelWidths;
        int[] pixelHeights;
        using (var pdf = File.OpenRead(PdfPath))
        {
            pageCount = Conversion.GetPageCount(pdf, leaveOpen: true, password: null);
            pixelWidths = new int[pageCount];
            pixelHeights = new int[pageCount];
            for (var page = 0; page < pageCount; page++)
            {
                var size = Conversion.GetPageSize(pdf, page, leaveOpen: true, password: null);
                pixelWidths[page] = DevicePixels(size.Width);
                pixelHeights[page] = DevicePixels(size.Height);
            }
        }

        Log(logPath, logGate, "baseline start " + MemoryText() + " pages=" + pageCount.ToString(CultureInfo.InvariantCulture) + " output=" + outputDirectory);

        var degree = Environment.ProcessorCount - 1;
        if (degree < 1)
            degree = 1;

        var executable = Environment.ProcessPath;
        if (string.IsNullOrEmpty(executable))
            throw new InvalidOperationException("Baseline executable was not found.");

        var runs = new WorkerRun?[degree];
        try
        {
            var dispatchStarted = Stopwatch.GetTimestamp();
            for (var worker = 0; worker < degree; worker++)
                StartWorker(runs, worker, degree, pageCount, pixelWidths, pixelHeights, outputDirectory, executable);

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
            var totals = new StageTotals[degree];
            for (var worker = 0; worker < degree; worker++)
            {
                var run = runs[worker] ?? throw new InvalidOperationException("Baseline worker did not start.");
                totals[worker] = FinishWorker(run, worker);
            }

            var joinMs = ElapsedMilliseconds(joinStarted);
            for (var worker = 0; worker < degree; worker++)
            {
                var run = runs[worker] ?? throw new InvalidOperationException("Baseline worker did not start.");
                foreach (var line in run.CopyPages())
                    Log(logPath, logGate, line);
            }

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
        finally
        {
            StopWorkers(runs);
        }
    }

    private static int Worker(string[] args)
    {
        var worker = int.Parse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture);
        var degree = int.Parse(args[2], NumberStyles.Integer, CultureInfo.InvariantCulture);
        var pageCount = int.Parse(args[3], NumberStyles.Integer, CultureInfo.InvariantCulture);
        var outputDirectory = args[4];
        var dimensionCount = args.Length - 5;
        if (worker < 0 || degree < 1 || worker >= degree || pageCount < 0 || outputDirectory.Length == 0
            || (dimensionCount & 1) != 0 || dimensionCount / 2 != pageCount)
            throw new InvalidOperationException("Baseline worker arguments are not valid.");

        var pixelWidths = new int[pageCount];
        var pixelHeights = new int[pageCount];
        for (var page = 0; page < pageCount; page++)
        {
            pixelWidths[page] = int.Parse(args[5 + (page * 2)], NumberStyles.Integer, CultureInfo.InvariantCulture);
            pixelHeights[page] = int.Parse(args[6 + (page * 2)], NumberStyles.Integer, CultureInfo.InvariantCulture);
            if (pixelWidths[page] < 1 || pixelHeights[page] < 1)
                throw new InvalidOperationException("Baseline worker arguments are not valid.");
        }

        var totals = RunWorker(worker, degree, pageCount, pixelWidths, pixelHeights, SequentialPack.ColorMap(), outputDirectory, Console.Out);
        Console.Out.WriteLine(WorkerTotalLine(totals));
        Console.Out.Flush();
        return 0;
    }

    private static void StartWorker(
        WorkerRun?[] runs,
        int worker,
        int degree,
        int pageCount,
        int[] pixelWidths,
        int[] pixelHeights,
        string outputDirectory,
        string executable)
    {
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
            WorkingDirectory = Environment.CurrentDirectory
        };
        start.ArgumentList.Add("worker");
        start.ArgumentList.Add(worker.ToString(CultureInfo.InvariantCulture));
        start.ArgumentList.Add(degree.ToString(CultureInfo.InvariantCulture));
        start.ArgumentList.Add(pageCount.ToString(CultureInfo.InvariantCulture));
        start.ArgumentList.Add(outputDirectory);
        for (var page = 0; page < pageCount; page++)
        {
            start.ArgumentList.Add(pixelWidths[page].ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(pixelHeights[page].ToString(CultureInfo.InvariantCulture));
        }

        var process = Process.Start(start)
            ?? throw new InvalidOperationException("Baseline worker did not start.");
        var run = new WorkerRun(process);
        runs[worker] = run;
        process.OutputDataReceived += (_, eventArgs) => AcceptOutput(run, eventArgs.Data);
        process.ErrorDataReceived += (_, eventArgs) => AcceptError(run, eventArgs.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        process.StandardInput.Close();
    }

    private static StageTotals FinishWorker(WorkerRun run, int worker)
    {
        run.Process.WaitForExit();
        lock (run.Gate)
        {
            if (run.Process.ExitCode != 0 || run.Failure.Length > 0 || !run.SawTotal)
            {
                throw new InvalidOperationException(
                    "Baseline worker "
                    + worker.ToString(CultureInfo.InvariantCulture)
                    + " failed. exit="
                    + run.Process.ExitCode.ToString(CultureInfo.InvariantCulture)
                    + " "
                    + run.Failure
                    + " "
                    + run.Error);
            }

            return run.Totals;
        }
    }

    private static void StopWorkers(WorkerRun?[] runs)
    {
        for (var index = 0; index < runs.Length; index++)
        {
            var run = runs[index];
            if (run is null)
                continue;

            try
            {
                if (!run.Process.HasExited)
                    run.Process.Kill(entireProcessTree: true);
            }
            catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
            }

            try
            {
                run.Process.WaitForExit(TimeSpan.FromSeconds(2));
            }
            catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
            }

            try
            {
                run.Process.Dispose();
            }
            catch (Exception error) when (error is InvalidOperationException or ObjectDisposedException)
            {
            }
        }
    }

    private static void AcceptOutput(WorkerRun run, string? line)
    {
        if (line is null)
            return;

        if (line.StartsWith(PagePrefix, StringComparison.Ordinal))
        {
            run.AddPage(line);
            return;
        }

        lock (run.Gate)
        {
            if (!line.StartsWith(WorkerTotalPrefix, StringComparison.Ordinal))
            {
                run.Failure = "Baseline worker wrote an unexpected line.";
                return;
            }

            if (run.SawTotal)
            {
                run.Failure = "Baseline worker reported two totals.";
                return;
            }

            try
            {
                run.Totals = ParseWorkerTotal(line);
                run.SawTotal = true;
            }
            catch (Exception error) when (error is InvalidOperationException or FormatException or OverflowException)
            {
                run.Failure = error.Message;
            }
        }
    }

    private static void AcceptError(WorkerRun run, string? line)
    {
        if (string.IsNullOrEmpty(line))
            return;

        lock (run.Gate)
        {
            if (run.Error.Length > 0)
                run.Error.Append('\n');

            run.Error.Append(line);
        }
    }

    private static string WorkerTotalLine(StageTotals totals)
    {
        return WorkerTotalPrefix
            + "raster-ms="
            + totals.RasterMs.ToString(CultureInfo.InvariantCulture)
            + " pack-ms="
            + totals.PackMs.ToString(CultureInfo.InvariantCulture)
            + " pure-write-ms="
            + totals.WriteMs.ToString(CultureInfo.InvariantCulture)
            + " page-work-ms="
            + totals.PageWorkMs.ToString(CultureInfo.InvariantCulture);
    }

    private static StageTotals ParseWorkerTotal(string line)
    {
        if (!line.StartsWith(WorkerTotalPrefix, StringComparison.Ordinal))
            throw new InvalidOperationException("Baseline worker total is missing.");

        var fields = line[WorkerTotalPrefix.Length..].Split(' ');
        if (fields.Length != 4)
            throw new InvalidOperationException("Baseline worker total is incomplete.");

        return new StageTotals
        {
            RasterMs = Field(fields[0], "raster-ms"),
            PackMs = Field(fields[1], "pack-ms"),
            WriteMs = Field(fields[2], "pure-write-ms"),
            PageWorkMs = Field(fields[3], "page-work-ms")
        };
    }

    private static long Field(string text, string name)
    {
        var prefix = name + "=";
        if (!text.StartsWith(prefix, StringComparison.Ordinal))
            throw new InvalidOperationException("Baseline worker total field is not " + name + ".");

        return long.Parse(text.AsSpan(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture);
    }

    private static StageTotals RunWorker(
        int worker,
        int degree,
        int pageCount,
        int[] pixelWidths,
        int[] pixelHeights,
        ushort[] colorMap,
        string outputDirectory,
        TextWriter writer)
    {
        var totals = new StageTotals();
        using var pdf = File.OpenRead(PdfPath);
        for (var page = worker; page < pageCount; page += degree)
        {
            var workStarted = Stopwatch.GetTimestamp();
            var pixelWidth = pixelWidths[page];
            var pixelHeight = pixelHeights[page];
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
            PaletteSidecar.Write(tiffPath);
            var writeMs = ElapsedMilliseconds(writeStarted);
            PaletteTiff.Check(tiffPath, bitmap.Width, bitmap.Height, packed.Length);
            var pageWorkMs = ElapsedMilliseconds(workStarted);

            totals.RasterMs += rasterMs;
            totals.PackMs += packMs;
            totals.WriteMs += writeMs;
            totals.PageWorkMs += pageWorkMs;
            WriteLine(
                writer,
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

    private static void WriteLine(TextWriter writer, string line)
    {
        writer.WriteLine(line);
        writer.Flush();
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

    private sealed class WorkerRun
    {
        private readonly List<string> _pages = new();

        public WorkerRun(Process process)
        {
            Process = process;
        }

        public Process Process { get; }

        public object Gate { get; } = new();

        public StageTotals Totals { get; set; }

        public bool SawTotal { get; set; }

        public string Failure { get; set; } = "";

        public StringBuilder Error { get; } = new();

        public void AddPage(string line)
        {
            lock (Gate)
                _pages.Add(line);
        }

        public string[] CopyPages()
        {
            lock (Gate)
                return _pages.ToArray();
        }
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
