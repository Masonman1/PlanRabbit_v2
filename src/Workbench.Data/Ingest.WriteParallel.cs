using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Workbench.Data;

public static partial class Ingest
{
    private const long MemoryReserveBytes = 3L * 1024 * 1024 * 1024;
    private const int RasterMemoryMultiplier = 2;
    private const int RasterBytesPerPixel = 4;

    public readonly record struct RasterPage(string Title, bool Ended, int? ExitCode);

    public static Action<RasterPage>? RasterProgress { get; set; }

    private readonly record struct ParallelPage(
        string SourcePath,
        string? Title,
        string Stem,
        int PlanPageCount,
        SourcePage Page);

    private static List<PageRow> WriteParallel(
        string jobPath,
        string pagesDirectory,
        IReadOnlyList<ParallelPage> pages,
        List<string> createdTiffs,
        Action<RasterPage>? progress)
    {
        var rows = new PageRow[pages.Count];
        var cap = ParallelCap(pages);
        var executable = pages.Count == 0 ? "" : RasterExecutable();
        var live = new List<RunningRaster>();
        var next = 0;
        Exception? failure = null;
        try
        {
            while ((failure is null && next < pages.Count) || live.Count > 0)
            {
                var slot = FinishedSlot(live);
                if (slot < 0
                    && live.Count > 0
                    && (failure is not null || live.Count >= cap || next >= pages.Count))
                    slot = WaitForAnyExit(live);

                if (slot >= 0)
                {
                    var finished = live[slot];
                    live.RemoveAt(slot);
                    try
                    {
                        rows[finished.Index] = FinishRaster(finished, jobPath, progress);
                    }
                    catch (Exception error)
                    {
                        failure ??= error;
                    }

                    continue;
                }

                if (failure is not null || next >= pages.Count)
                    break;

                try
                {
                    live.Add(StartRaster(
                        executable,
                        jobPath,
                        pagesDirectory,
                        pages[next],
                        next,
                        createdTiffs,
                        progress));
                    next++;
                }
                catch (Exception error)
                {
                    failure = error;
                }
            }
        }
        finally
        {
            StopRemaining(live, progress);
        }

        if (failure is not null)
            throw failure;

        return new List<PageRow>(rows);
    }

    private static void ReportRasterPage(Action<RasterPage>? progress, string title, bool ended, Process? process)
    {
        int? exitCode = null;
        if (ended)
            exitCode = RasterExitCode(process);

        progress?.Invoke(new RasterPage(title, ended, exitCode));
    }

    private static int? RasterExitCode(Process? process)
    {
        if (process is null)
            return null;

        try
        {
            if (!process.HasExited)
                return null;

            return process.ExitCode;
        }
        catch (Exception error) when (error is InvalidOperationException or ObjectDisposedException)
        {
            return null;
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

    private static void StopRemaining(List<RunningRaster> live, Action<RasterPage>? progress)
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
                    ReportRasterPage(progress, running.Title, true, running.Process);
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

    // AvailablePhys is the Memory "Available Bytes" counter. Reserve 3 GiB. The multiplier is 2 on the largest page RGBA size.
    private static int ParallelCap(IReadOnlyList<ParallelPage> pages)
    {
        long largest = 0;
        foreach (var page in pages)
        {
            var width = (long)DevicePixels(page.Page.WidthPoints);
            var height = (long)DevicePixels(page.Page.HeightPoints);
            var bytes = width * height * RasterBytesPerPixel;
            if (bytes > largest)
                largest = bytes;
        }

        var byMemory = largest > 0
            ? (AvailablePhysicalBytes() - MemoryReserveBytes) / (largest * RasterMemoryMultiplier)
            : 1L;
        var byProcessor = (long)Environment.ProcessorCount - 1;
        var cap = byProcessor;
        if (byMemory < cap)
            cap = byMemory;
        if (cap < 1)
            cap = 1;

        return (int)cap;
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
        ParallelPage page,
        int index,
        List<string> createdTiffs,
        Action<RasterPage>? progress)
    {
        var sourcePage = page.Page;
        var title = page.Title ?? (page.PlanPageCount == 1
            ? page.Stem
            : page.Stem + "_p" + sourcePage.Number.ToString("000", CultureInfo.InvariantCulture));
        ReportRasterPage(progress, title, false, null);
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

            var request = new RasterRequest(jobPath, page.SourcePath, sourcePage, tiffPath, resultPath);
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
                ReportRasterPage(progress, title, true, owned);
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
        Action<RasterPage>? progress)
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
                running.Request.SourcePath,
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
                ReportRasterPage(progress, running.Title, true, running.Process);
            }
            finally
            {
                running.Process.Dispose();
                running.Done.Dispose();
            }
        }
    }
}
