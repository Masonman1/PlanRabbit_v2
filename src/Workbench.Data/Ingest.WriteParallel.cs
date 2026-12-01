using System.Collections.Concurrent;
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

    private readonly record struct PendingPage(int Index, ParallelPage Page);

    private static List<PageRow> WriteParallel(
        string jobPath,
        string pagesDirectory,
        RasterInbox inbox,
        List<string> createdTiffs,
        Action<RasterPage>? progress)
    {
        var rows = new List<PageRow>();
        var waiting = new Queue<PendingPage>();
        var live = new List<RunningRaster>();
        long largest = 0;
        var cap = 1;
        var sized = false;
        var executable = "";
        Exception? failure = null;
        try
        {
            while (true)
            {
                while (inbox.TryTake(out var arrived))
                    AcceptPage(arrived, rows, waiting, live, ref largest, ref cap, ref sized);

                if (inbox.Failure is not null)
                    failure ??= inbox.Failure;

                var slot = FinishedSlot(live);
                if (slot >= 0)
                {
                    Reap(slot);
                    continue;
                }

                if (failure is null && waiting.Count > 0 && live.Count < cap)
                {
                    var next = waiting.Dequeue();
                    if (executable.Length == 0)
                        executable = RasterExecutable();

                    try
                    {
                        live.Add(StartRaster(
                            executable,
                            jobPath,
                            pagesDirectory,
                            next.Page,
                            next.Index,
                            createdTiffs,
                            progress));
                    }
                    catch (Exception error)
                    {
                        failure = error;
                    }

                    continue;
                }

                if (failure is not null && live.Count == 0)
                    break;

                if (live.Count > 0
                    && (failure is not null || live.Count >= cap || (inbox.IsAddingCompleted && waiting.Count == 0)))
                {
                    while (inbox.TryTake(out var late))
                        AcceptPage(late, rows, waiting, live, ref largest, ref cap, ref sized);

                    if (inbox.Failure is not null)
                        failure ??= inbox.Failure;

                    if (failure is null && waiting.Count > 0 && live.Count < cap)
                        continue;

                    var producerSettled = failure is not null || inbox.IsAddingCompleted;
                    slot = WaitForAnyExit(live, producerSettled ? Timeout.Infinite : 200);
                    if (slot >= 0)
                        Reap(slot);

                    continue;
                }

                if (inbox.IsAddingCompleted)
                {
                    while (inbox.TryTake(out var late))
                        AcceptPage(late, rows, waiting, live, ref largest, ref cap, ref sized);

                    if (inbox.Failure is not null)
                        failure ??= inbox.Failure;

                    if (live.Count == 0 && waiting.Count == 0)
                        break;

                    continue;
                }

                if (inbox.TryTake(out var pending, 200))
                    AcceptPage(pending, rows, waiting, live, ref largest, ref cap, ref sized);
            }
        }
        finally
        {
            StopRemaining(live, progress);
        }

        if (inbox.Failure is not null)
            failure ??= inbox.Failure;

        if (failure is not null)
            throw failure;

        return rows;

        void Reap(int finishedSlot)
        {
            var finished = live[finishedSlot];
            live.RemoveAt(finishedSlot);
            ApplyCap(ref cap, ref sized, largest, false, live.Count);
            try
            {
                rows[finished.Index] = FinishRaster(finished, jobPath, progress);
            }
            catch (Exception error)
            {
                failure ??= error;
            }
        }
    }

    private static void AcceptPage(
        ParallelPage arrived,
        List<PageRow> rows,
        Queue<PendingPage> waiting,
        List<RunningRaster> live,
        ref long largest,
        ref int cap,
        ref bool sized)
    {
        var bytes = RgbaBytes(arrived);
        var larger = sized && bytes > largest;
        if (bytes > largest)
            largest = bytes;

        ApplyCap(ref cap, ref sized, largest, larger, live.Count);
        waiting.Enqueue(new PendingPage(rows.Count, arrived));
        rows.Add(default);
    }

    private static long RgbaBytes(ParallelPage page)
    {
        var width = (long)DevicePixels(page.Page.WidthPoints);
        var height = (long)DevicePixels(page.Page.HeightPoints);
        return width * height * RasterBytesPerPixel;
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

    private static int WaitForAnyExit(List<RunningRaster> live, int timeoutMilliseconds)
    {
        var handles = new WaitHandle[live.Count];
        for (var index = 0; index < live.Count; index++)
            handles[index] = live[index].Done.WaitHandle;

        var waited = 0;
        while (true)
        {
            var slice = 200;
            if (timeoutMilliseconds >= 0 && waited + slice > timeoutMilliseconds)
                slice = timeoutMilliseconds - waited;

            var slot = slice == 0
                ? WaitHandle.WaitTimeout
                : WaitHandle.WaitAny(handles, slice);
            if (slot != WaitHandle.WaitTimeout)
                return slot;

            for (var index = 0; index < live.Count; index++)
            {
                if (!live[index].Process.HasExited)
                    continue;

                live[index].Done.Set();
                return index;
            }

            if (timeoutMilliseconds < 0)
                continue;

            waited += slice;
            if (waited >= timeoutMilliseconds)
                return -1;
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
    // The cap is that figure for the largest page seen. It is not raised while a child is running, and a larger page does not raise it.
    // A drop stops at the live count so a running child is never above the cap.
    private static int ParallelCap(long largest)
    {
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

    private static void ApplyCap(ref int cap, ref bool sized, long largest, bool largerPage, int liveCount)
    {
        var formula = ParallelCap(largest);
        if (!sized)
        {
            cap = formula;
            sized = true;
            return;
        }

        if (formula > cap)
        {
            if (liveCount == 0 && !largerPage)
                cap = formula;

            return;
        }

        if (formula < cap)
            cap = formula < liveCount ? liveCount : formula;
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

    private sealed class RasterInbox : IDisposable
    {
        private readonly BlockingCollection<ParallelPage> _pages = new();

        private Exception? _failure;

        public Exception? Failure => Volatile.Read(ref _failure);

        public bool IsAddingCompleted => _pages.IsAddingCompleted;

        public void Add(ParallelPage page) => _pages.Add(page);

        public void Complete() => _pages.CompleteAdding();

        public void Fail(Exception error)
        {
            Interlocked.CompareExchange(ref _failure, error, null);
            try
            {
                _pages.CompleteAdding();
            }
            catch (InvalidOperationException)
            {
            }
        }

        public bool TryTake(out ParallelPage page) => _pages.TryTake(out page);

        public bool TryTake(out ParallelPage page, int milliseconds) => _pages.TryTake(out page, milliseconds);

        public void Dispose() => _pages.Dispose();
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
