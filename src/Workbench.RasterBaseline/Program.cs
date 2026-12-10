using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using PDFtoImage;
using SkiaSharp;
using Workbench.Data;

namespace Workbench.RasterBaseline;

static class Program
{
    private const int Dpi = 200;

    private const string PdfPath = @"C:\Users\jfcla\W Waterproofing LLC\Project Management - Documents\00 - Proposals\Novel University Hill Parking Deck\20908 - NOVEL University Hill Multifamily PD 2025.03.19.pdf";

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

        var logGate = new Lock();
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

        Log(logPath, logGate, $"baseline start {MemoryText()} pages={pageCount.Invariant} output={outputDirectory}");

        var degree = Math.Max(1, Environment.ProcessorCount - 1);
        var executable = Environment.ProcessPath;
        if (string.IsNullOrEmpty(executable))
            throw new InvalidOperationException("Baseline executable was not found.");

        var runs = new WorkerRun?[degree];
        try
        {
            for (var worker = 0; worker < degree; worker++)
                StartWorker(runs, worker, degree, pageCount, pixelWidths, pixelHeights, outputDirectory, executable);

            Log(logPath, logGate, $"baseline dispatch workers={degree.Invariant} {MemoryText()}");

            for (var worker = 0; worker < degree; worker++)
            {
                var run = runs[worker] ?? throw new InvalidOperationException("Baseline worker did not start.");
                FinishWorker(run, worker);
            }

            for (var worker = 0; worker < degree; worker++)
            {
                var run = runs[worker] ?? throw new InvalidOperationException("Baseline worker did not start.");
                foreach (var line in run.CopyPages())
                    Log(logPath, logGate, line);
            }

            Log(logPath, logGate, $"baseline join {MemoryText()}");

            wall.Stop();
            Log(
                logPath,
                logGate,
                $"baseline total wall-ms={wall.ElapsedMilliseconds.Invariant} workers={degree.Invariant} pages={pageCount.Invariant} {MemoryText()}");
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

        RunWorker(worker, degree, pageCount, pixelWidths, pixelHeights, SequentialPack.ColorMap(), outputDirectory, Console.Out);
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
        start.ArgumentList.Add(worker.Invariant);
        start.ArgumentList.Add(degree.Invariant);
        start.ArgumentList.Add(pageCount.Invariant);
        start.ArgumentList.Add(outputDirectory);
        for (var page = 0; page < pageCount; page++)
        {
            start.ArgumentList.Add(pixelWidths[page].Invariant);
            start.ArgumentList.Add(pixelHeights[page].Invariant);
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

    private static void FinishWorker(WorkerRun run, int worker)
    {
        run.Process.WaitForExit();
        lock (run.Gate)
        {
            if (run.Process.ExitCode != 0 || run.Failure.Length > 0)
            {
                throw new InvalidOperationException(
                    $"Baseline worker {worker.Invariant} failed. exit={run.Process.ExitCode.Invariant} {run.Failure} {run.Error}");
            }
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
            run.Failure = "Baseline worker wrote an unexpected line.";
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

    private static void RunWorker(
        int worker,
        int degree,
        int pageCount,
        int[] pixelWidths,
        int[] pixelHeights,
        ushort[] colorMap,
        string outputDirectory,
        TextWriter writer)
    {
        using var pdf = File.OpenRead(PdfPath);
        for (var page = worker; page < pageCount; page += degree)
        {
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

            using var bitmap = Conversion.ToImage(pdf, page, leaveOpen: true, password: null, options: options);
            if (bitmap.Width != pixelWidth || bitmap.Height != pixelHeight)
                throw new InvalidOperationException("Raster size does not match the page size at 200 DPI.");

            var packed = SequentialPack.Pack(bitmap);
            var tiffPath = Path.Combine(outputDirectory, "page-" + page.ToString("000", CultureInfo.InvariantCulture) + ".tif");
            PaletteTiff.Write(tiffPath, bitmap.Width, bitmap.Height, packed, colorMap);
            PaletteSidecar.Write(tiffPath);
            PaletteTiff.Check(tiffPath, bitmap.Width, bitmap.Height, packed.Length);
            WriteLine(
                writer,
                $"baseline page={page.Invariant} bytes={packed.Length.Invariant} width={bitmap.Width.Invariant} height={bitmap.Height.Invariant} {MemoryText()}");
        }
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

    private static void Log(string path, Lock gate, string line)
    {
        lock (gate)
        {
            Console.WriteLine(line);
            File.AppendAllText(path, line + "\n", Utf8);
        }
    }

    private sealed class WorkerRun(Process process)
    {
        private readonly List<string> _pages = [];

        public Process Process { get; } = process;

        public Lock Gate { get; } = new();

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
                return [.. _pages];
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
        return $"peakWorkingSet={process.PeakWorkingSet64.Invariant} availablePhys={AvailablePhysicalBytes().Invariant} workingSet={process.WorkingSet64.Invariant}";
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

file static class InvariantText
{
    extension(int value)
    {
        public string Invariant => value.ToString(CultureInfo.InvariantCulture);
    }

    extension(long value)
    {
        public string Invariant => value.ToString(CultureInfo.InvariantCulture);
    }
}
