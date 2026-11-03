using System.Diagnostics;
using System.Globalization;

namespace Workbench.Data;

public static partial class Ingest
{
    private const long ParallelByteBudget = (long)(1.5 * 1024 * 1024 * 1024);
    private const int ParallelWorkerLimit = 4;
    private const int RasterBytesPerPixel = 4;
    private const string RasterArgument = "raster";
    private const int RasterArgCount = 8;

    private static List<PageRow> WriteParallel(
        string jobPath,
        string pagesDirectory,
        string sourcePath,
        string? planTitle,
        string stem,
        IReadOnlyList<SourcePage> sourcePages,
        List<string> createdTiffs,
        Action<string>? onPage)
    {
        var rows = new PageRow[sourcePages.Count];
        var cap = ParallelCap(sourcePages);
        var executable = sourcePages.Count == 0 ? "" : RasterExecutable();
        var live = new List<RunningRaster>();
        var next = 0;
        Exception? failure = null;
        try
        {
            while ((failure is null && next < sourcePages.Count) || live.Count > 0)
            {
                var slot = FinishedSlot(live);
                ReportStarter(onPage, "FinishedSlot " + slot.ToString(CultureInfo.InvariantCulture), live.Count);
                if (slot < 0
                    && live.Count > 0
                    && (failure is not null || live.Count >= cap || next >= sourcePages.Count))
                {
                    ReportStarter(onPage, "entered WaitForAnyExit", live.Count);
                    slot = WaitForAnyExit(live);
                    ReportStarter(onPage, "left WaitForAnyExit " + slot.ToString(CultureInfo.InvariantCulture), live.Count);
                }

                if (slot >= 0)
                {
                    var finished = live[slot];
                    live.RemoveAt(slot);
                    try
                    {
                        rows[finished.Index] = FinishRaster(finished, jobPath, sourcePath, onPage);
                    }
                    catch (Exception error)
                    {
                        failure ??= error;
                    }

                    ReportFlight(onPage, cap, live.Count);
                    continue;
                }

                if (failure is not null || next >= sourcePages.Count)
                    break;

                try
                {
                    ReportStarter(onPage, "about to start", live.Count);
                    live.Add(StartRaster(
                        executable,
                        jobPath,
                        pagesDirectory,
                        sourcePath,
                        planTitle,
                        stem,
                        sourcePages,
                        next,
                        createdTiffs,
                        onPage));
                    next++;
                    ReportStarter(onPage, "StartRaster returned", live.Count);
                    ReportFlight(onPage, cap, live.Count);
                }
                catch (Exception error)
                {
                    failure = error;
                }
            }
        }
        finally
        {
            StopRemaining(live, onPage);
        }

        if (failure is not null)
            throw failure;

        return new List<PageRow>(rows);
    }

    private static void ReportFlight(Action<string>? onPage, int cap, int live)
    {
        onPage?.Invoke(
            cap.ToString(CultureInfo.InvariantCulture)
            + " live "
            + live.ToString(CultureInfo.InvariantCulture));
    }

    private static void ReportStarter(Action<string>? onPage, string point, int live)
    {
        onPage?.Invoke(
            DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)
            + " "
            + point
            + " live "
            + live.ToString(CultureInfo.InvariantCulture));
    }

    private static void ReportPageEnd(Action<string>? onPage, string title, Process? process)
    {
        var ended = DateTime.Now;
        onPage?.Invoke(
            title
            + " end "
            + ended.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)
            + " exit "
            + RasterExitCode(process));
    }

    private static string RasterExitCode(Process? process)
    {
        if (process is null)
            return "none";

        try
        {
            if (!process.HasExited)
                return "none";

            return process.ExitCode.ToString(CultureInfo.InvariantCulture);
        }
        catch (Exception error) when (error is InvalidOperationException or ObjectDisposedException)
        {
            return "none";
        }
    }

    private static int FinishedSlot(List<RunningRaster> live)
    {
        for (var index = 0; index < live.Count; index++)
        {
            if (live[index].Done.IsSet)
                return index;
        }

        return -1;
    }

    private static int WaitForAnyExit(List<RunningRaster> live)
    {
        var handles = new WaitHandle[live.Count];
        for (var index = 0; index < live.Count; index++)
            handles[index] = live[index].Done.WaitHandle;

        while (true)
        {
            var slot = WaitHandle.WaitAny(handles, 200);
            if (slot != WaitHandle.WaitTimeout)
                return slot;

            for (var index = 0; index < live.Count; index++)
            {
                if (!live[index].Process.HasExited)
                    continue;

                live[index].Done.Set();
                return index;
            }
        }
    }

    private static void StopRemaining(List<RunningRaster> live, Action<string>? onPage)
    {
        for (var index = live.Count - 1; index >= 0; index--)
        {
            var running = live[index];
            try
            {
                if (!running.Process.HasExited)
                    running.Process.Kill(entireProcessTree: true);

                running.Process.WaitForExit();
            }
            catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
            }
            finally
            {
                try
                {
                    DeleteCreated(new List<string> { running.Request.ResultPath });
                    ReportPageEnd(onPage, running.Title, running.Process);
                }
                finally
                {
                    running.Process.Dispose();
                    running.Done.Dispose();
                }
            }
        }

        live.Clear();
    }

    private static int ParallelCap(IReadOnlyList<SourcePage> sourcePages)
    {
        long largest = 0;
        foreach (var sourcePage in sourcePages)
        {
            var width = (long)DevicePixels(sourcePage.WidthPoints);
            var height = (long)DevicePixels(sourcePage.HeightPoints);
            var bytes = width * height * RasterBytesPerPixel;
            if (bytes > largest)
                largest = bytes;
        }

        var byMemory = largest > 0 ? ParallelByteBudget / largest : 1L;
        var byProcessor = (long)Environment.ProcessorCount - 1;
        var cap = byProcessor;
        if (byMemory < cap)
            cap = byMemory;
        if (ParallelWorkerLimit < cap)
            cap = ParallelWorkerLimit;
        if (cap < 1)
            cap = 1;

        return (int)cap;
    }

    public static bool IsRasterArgument(IReadOnlyList<string> args)
    {
        return args.Count > 0 && string.Equals(args[0], RasterArgument, StringComparison.Ordinal);
    }

    public static int ExecuteRaster(string[] args)
    {
        string? resultPath = null;
        try
        {
            var request = ParseRaster(args);
            resultPath = request.ResultPath;
            var photometric = WritePage(request.JobPath, request.SourcePath, request.Page, request.TiffPath);
            File.WriteAllText(resultPath, photometric);
            return 0;
        }
        catch (Exception error)
        {
            if (!string.IsNullOrEmpty(resultPath))
            {
                try
                {
                    File.WriteAllText(resultPath, error.Message);
                }
                catch (Exception writeError) when (writeError is IOException or UnauthorizedAccessException)
                {
                }
            }

            return 1;
        }
    }

    private static string RasterExecutable()
    {
        var location = typeof(Ingest).Assembly.Location;
        var directory = Path.GetDirectoryName(location);
        if (string.IsNullOrEmpty(directory))
            throw new FileNotFoundException("Raster executable was not found.");

        var executable = Path.Combine(directory, "Workbench.Raster.exe");
        if (!File.Exists(executable))
            throw new FileNotFoundException("Raster executable was not found.", executable);

        return executable;
    }

    private readonly record struct RasterRequest(
        string JobPath,
        string SourcePath,
        SourcePage Page,
        string TiffPath,
        string ResultPath);

    private static string[] ArgumentsFor(RasterRequest request)
    {
        return new[]
        {
            RasterArgument,
            request.JobPath,
            request.SourcePath,
            request.Page.Number.ToString(CultureInfo.InvariantCulture),
            request.Page.WidthPoints.ToString("R", CultureInfo.InvariantCulture),
            request.Page.HeightPoints.ToString("R", CultureInfo.InvariantCulture),
            request.TiffPath,
            request.ResultPath
        };
    }

    private static RasterRequest ParseRaster(string[] args)
    {
        if (args.Length != RasterArgCount || !IsRasterArgument(args))
            throw new InvalidOperationException("Raster arguments are incomplete.");

        return new RasterRequest(
            args[1],
            args[2],
            new SourcePage(
                int.Parse(args[3], NumberStyles.Integer, CultureInfo.InvariantCulture),
                double.Parse(args[4], NumberStyles.Float, CultureInfo.InvariantCulture),
                double.Parse(args[5], NumberStyles.Float, CultureInfo.InvariantCulture)),
            args[6],
            args[7]);
    }

    private sealed class RunningRaster
    {
        public RunningRaster(int index, string title, RasterRequest request, Process process)
        {
            Index = index;
            Title = title;
            Request = request;
            Process = process;
        }

        public int Index { get; }

        public string Title { get; }

        public RasterRequest Request { get; }

        public Process Process { get; }

        public ManualResetEventSlim Done { get; } = new ManualResetEventSlim(false);
    }

    private static RunningRaster StartRaster(
        string executable,
        string jobPath,
        string pagesDirectory,
        string sourcePath,
        string? planTitle,
        string stem,
        IReadOnlyList<SourcePage> sourcePages,
        int index,
        List<string> createdTiffs,
        Action<string>? onPage)
    {
        var sourcePage = sourcePages[index];
        var title = planTitle ?? (sourcePages.Count == 1
            ? stem
            : stem + "_p" + sourcePage.Number.ToString("000", CultureInfo.InvariantCulture));
        var started = DateTime.Now;
        onPage?.Invoke(title + " start " + started.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture));
        var resultPath = Path.GetTempFileName();
        Process? process = null;
        RunningRaster? running = null;
        try
        {
            string tiffPath;
            lock (TiffNames)
            {
                tiffPath = TiffPath(pagesDirectory, FileNameSanitizer.Sanitize(title));
                createdTiffs.Add(tiffPath);
                // The file exists before the lock drops so the next page cannot take this name.
                File.WriteAllBytes(tiffPath, Array.Empty<byte>());
            }

            var request = new RasterRequest(jobPath, sourcePath, sourcePage, tiffPath, resultPath);
            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            foreach (var argument in ArgumentsFor(request))
                start.ArgumentList.Add(argument);

            process = Process.Start(start)
                ?? throw new InvalidOperationException("Raster process did not start.");
            running = new RunningRaster(index, title, request, process);
            process = null;
            running.Process.EnableRaisingEvents = true;
            var startedRunning = running;
            running.Process.Exited += (_, _) =>
            {
                try
                {
                    startedRunning.Done.Set();
                }
                catch (ObjectDisposedException)
                {
                }
            };
            if (running.Process.HasExited)
                running.Done.Set();

            running = null;
            return startedRunning;
        }
        catch
        {
            var owned = process ?? running?.Process;
            if (owned is not null)
            {
                try
                {
                    if (!owned.HasExited)
                        owned.Kill(entireProcessTree: true);
                    owned.WaitForExit();
                }
                catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                }
            }

            try
            {
                ReportPageEnd(onPage, title, owned);
            }
            finally
            {
                owned?.Dispose();
                running?.Done.Dispose();
                DeleteCreated(new List<string> { resultPath });
            }

            throw;
        }
    }

    private static PageRow FinishRaster(
        RunningRaster running,
        string jobPath,
        string sourcePath,
        Action<string>? onPage)
    {
        try
        {
            running.Process.WaitForExit();
            var resultPath = running.Request.ResultPath;
            if (running.Process.ExitCode != 0)
            {
                var detail = File.Exists(resultPath) ? File.ReadAllText(resultPath).Trim() : "";
                throw new InvalidOperationException(detail.Length == 0 ? "Raster process failed." : detail);
            }

            var photometric = File.Exists(resultPath) ? File.ReadAllText(resultPath).Trim() : "";
            return PageRowFor(
                jobPath,
                sourcePath,
                running.Request.Page,
                running.Title,
                running.Request.TiffPath,
                photometric);
        }
        finally
        {
            DeleteCreated(new List<string> { running.Request.ResultPath });
            try
            {
                ReportPageEnd(onPage, running.Title, running.Process);
            }
            finally
            {
                running.Process.Dispose();
                running.Done.Dispose();
            }
        }
    }
}
