using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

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

    private readonly record struct PendingPage(int Index, ParallelPage Page, long QueuedAt);

    private static List<PageRow> WriteParallel(
        string jobPath,
        string pagesDirectory,
        RasterInbox inbox,
        List<string> createdTiffs,
        Action<RasterPage>? progress,
        Action<string>? log)
    {
        var rows = new List<PageRow>();
        var waiting = new Queue<PendingPage>();
        var live = new List<RunningRaster>();
        long largest = 0;
        var cap = 1;
        var sized = false;
        var executable = "";
        Exception? failure = null;
        var reuses = 0;
        var freshStarts = 0;
        try
        {
            while (true)
            {
                long queuedAt;
                while (inbox.TryTake(out var arrived, out queuedAt))
                    AcceptPage(arrived, queuedAt, rows, waiting, live, ref largest, ref cap, ref sized, log);

                if (inbox.Failure is not null)
                    failure ??= inbox.Failure;

                var slot = FinishedSlot(live);
                if (slot >= 0)
                {
                    Reap(slot);
                    continue;
                }

                if (failure is null && waiting.Count > 0 && (IdleSlot(live) >= 0 || live.Count < cap))
                {
                    var next = waiting.Dequeue();
                    LogIngestTiming(
                        "producer-delay",
                        IngestMilliseconds(next.QueuedAt)
                        + " page="
                        + next.Index.ToString(CultureInfo.InvariantCulture),
                        log);
                    if (executable.Length == 0)
                        executable = RasterExecutable();

                    RunningRaster? reuse = null;
                    var idle = IdleSlot(live);
                    if (idle >= 0)
                        reuse = live[idle];

                    try
                    {
                        if (reuse is not null)
                        {
                            reuses++;
                            SendPage(
                                reuse,
                                jobPath,
                                pagesDirectory,
                                next.Page,
                                next.Index,
                                createdTiffs,
                                progress,
                                log);
                        }
                        else
                        {
                            freshStarts++;
                            live.Add(StartRaster(
                                executable,
                                jobPath,
                                pagesDirectory,
                                next.Page,
                                next.Index,
                                createdTiffs,
                                progress,
                                log));
                        }

                        LogPoolMoment("assign", next.Index, waiting.Count, live, log);
                    }
                    catch (Exception error)
                    {
                        failure = error;
                        if (reuse is not null)
                        {
                            live.Remove(reuse);
                            KillWorker(reuse, log);
                        }
                    }

                    continue;
                }

                if (failure is not null && !AnyBusy(live))
                    break;

                if (AnyBusy(live)
                    && (failure is not null
                        || (IdleSlot(live) < 0 && live.Count >= cap)
                        || (inbox.IsAddingCompleted && waiting.Count == 0)))
                {
                    while (inbox.TryTake(out var late, out queuedAt))
                        AcceptPage(late, queuedAt, rows, waiting, live, ref largest, ref cap, ref sized, log);

                    if (inbox.Failure is not null)
                        failure ??= inbox.Failure;

                    if (failure is null && waiting.Count > 0 && (IdleSlot(live) >= 0 || live.Count < cap))
                        continue;

                    var producerSettled = failure is not null || inbox.IsAddingCompleted;
                    slot = WaitForAnyExit(live, producerSettled ? Timeout.Infinite : 200);
                    if (slot >= 0)
                        Reap(slot);

                    continue;
                }

                if (inbox.IsAddingCompleted)
                {
                    while (inbox.TryTake(out var late, out queuedAt))
                        AcceptPage(late, queuedAt, rows, waiting, live, ref largest, ref cap, ref sized, log);

                    if (inbox.Failure is not null)
                        failure ??= inbox.Failure;

                    if (!AnyBusy(live) && waiting.Count == 0)
                        break;

                    continue;
                }

                if (inbox.TryTake(out var pending, out queuedAt, 200))
                    AcceptPage(pending, queuedAt, rows, waiting, live, ref largest, ref cap, ref sized, log);
            }
        }
        finally
        {
            try
            {
                StopRemaining(live, progress, log);
            }
            finally
            {
                LogIngestTiming(
                    "workers",
                    "reuses="
                    + reuses.ToString(CultureInfo.InvariantCulture)
                    + " freshStarts="
                    + freshStarts.ToString(CultureInfo.InvariantCulture),
                    log);
            }
        }

        if (inbox.Failure is not null)
            failure ??= inbox.Failure;

        if (failure is not null)
            throw failure;

        return rows;

        void Reap(int finishedSlot)
        {
            var started = Stopwatch.GetTimestamp();
            var finished = live[finishedSlot];
            if (finished.Busy)
            {
                var finishStarted = Stopwatch.GetTimestamp();
                try
                {
                    rows[finished.Index] = FinishRaster(finished, jobPath, progress);
                }
                catch (Exception error)
                {
                    failure ??= error;
                }
                finally
                {
                    LogIngestTiming(
                        "finish-raster",
                        IngestMilliseconds(finishStarted)
                        + " page="
                        + finished.Index.ToString(CultureInfo.InvariantCulture),
                        log);
                }
            }

            if (finished.Closed || finished.Process.HasExited)
            {
                live.RemoveAt(finishedSlot);
                KillWorker(finished, log);
            }
            else
                finished.Release();

            ApplyCap(ref cap, ref sized, largest, false, live.Count, log);
            LogIngestTiming(
                "reap",
                IngestMilliseconds(started)
                + " page="
                + finished.Index.ToString(CultureInfo.InvariantCulture),
                log);
            LogPoolMoment("reap", finished.Index, waiting.Count, live, log);
        }
    }

    private static void AcceptPage(
        ParallelPage arrived,
        long queuedAt,
        List<PageRow> rows,
        Queue<PendingPage> waiting,
        List<RunningRaster> live,
        ref long largest,
        ref int cap,
        ref bool sized,
        Action<string>? log)
    {
        var bytes = RgbaBytes(arrived);
        var larger = sized && bytes > largest;
        if (bytes > largest)
            largest = bytes;

        ApplyCap(ref cap, ref sized, largest, larger, live.Count, log);
        waiting.Enqueue(new PendingPage(rows.Count, arrived, queuedAt));
        rows.Add(default);
    }

    private static long RgbaBytes(ParallelPage page)
    {
        var width = (long)DevicePixels(page.Page.WidthPoints);
        var height = (long)DevicePixels(page.Page.HeightPoints);
        return width * height * RasterBytesPerPixel;
    }

    private static void ReportRasterPage(Action<RasterPage>? progress, string title, bool ended, int? exitCode)
    {
        progress?.Invoke(new RasterPage(title, ended, exitCode));
    }

    private static int FinishedSlot(List<RunningRaster> live)
    {
        for (var index = 0; index < live.Count; index++)
        {
            var worker = live[index];
            if (worker.Busy && (worker.Done.IsSet || worker.Closed || worker.Process.HasExited))
                return index;

            if (!worker.Busy && (worker.Process.HasExited || worker.Closed))
                return index;
        }

        return -1;
    }

    private static int IdleSlot(List<RunningRaster> live)
    {
        for (var index = 0; index < live.Count; index++)
        {
            var worker = live[index];
            if (!worker.Busy && !worker.Closed && !worker.Process.HasExited)
                return index;
        }

        return -1;
    }

    private static bool AnyBusy(List<RunningRaster> live)
    {
        for (var index = 0; index < live.Count; index++)
        {
            if (live[index].Busy)
                return true;
        }

        return false;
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

    private static void StopRemaining(List<RunningRaster> live, Action<RasterPage>? progress, Action<string>? log)
    {
        for (var index = live.Count - 1; index >= 0; index--)
        {
            var running = live[index];
            var busy = running.Busy;
            var title = running.Title;
            var resultPath = busy ? running.Request.ResultPath : "";
            try
            {
                KillWorker(running, log);
            }
            finally
            {
                if (busy)
                {
                    DeleteCreated(new List<string> { resultPath });
                    ReportRasterPage(progress, title, true, 1);
                }
            }
        }

        live.Clear();
    }

    // AvailablePhys is the Memory "Available Bytes" counter. Reserve 3 GiB. The multiplier is 2 on the largest page RGBA size.
    // The cap is that figure for the largest page seen. It is not raised while a child is running, and a larger page does not raise it.
    // A drop stops at the live count so a running child is never above the cap.
    private static int ParallelCap(long largest, long availablePhysical, int processorCount)
    {
        var byMemory = largest > 0
            ? (availablePhysical - MemoryReserveBytes) / (largest * RasterMemoryMultiplier)
            : 1L;
        var byProcessor = (long)processorCount - 1;
        var cap = byProcessor;
        if (byMemory < cap)
            cap = byMemory;
        if (cap < 1)
            cap = 1;

        return (int)cap;
    }

    private static void ApplyCap(ref int cap, ref bool sized, long largest, bool largerPage, int liveCount, Action<string>? log)
    {
        var freeRam = AvailablePhysicalBytes();
        var processors = Environment.ProcessorCount;
        var formula = ParallelCap(largest, freeRam, processors);
        var previous = cap;
        var first = !sized;
        if (!sized)
        {
            cap = formula;
            sized = true;
        }
        else if (formula > cap)
        {
            if (liveCount == 0 && !largerPage)
                cap = formula;
        }
        else if (formula < cap)
        {
            cap = formula < liveCount ? liveCount : formula;
        }

        if (first || cap != previous)
        {
            LogIngestTiming(
                "cap",
                "previous="
                + previous.ToString(CultureInfo.InvariantCulture)
                + " new="
                + cap.ToString(CultureInfo.InvariantCulture)
                + " largest="
                + largest.ToString(CultureInfo.InvariantCulture)
                + " freeRam="
                + freeRam.ToString(CultureInfo.InvariantCulture)
                + " processors="
                + processors.ToString(CultureInfo.InvariantCulture),
                log);
        }
    }

    private static void LogPoolMoment(string point, int pageIndex, int queueDepth, List<RunningRaster> live, Action<string>? log)
    {
        LogIngestTiming(
            "pool-" + point,
            "queue="
            + queueDepth.ToString(CultureInfo.InvariantCulture)
            + " live="
            + live.Count.ToString(CultureInfo.InvariantCulture)
            + " peakWorkingSet="
            + PeakChildWorkingSet(live).ToString(CultureInfo.InvariantCulture)
            + " availablePhys="
            + AvailablePhysicalBytes().ToString(CultureInfo.InvariantCulture)
            + " page="
            + pageIndex.ToString(CultureInfo.InvariantCulture),
            log);
    }

    private static long PeakChildWorkingSet(List<RunningRaster> live)
    {
        long peak = 0;
        for (var index = 0; index < live.Count; index++)
        {
            long working;
            try
            {
                var process = live[index].Process;
                process.Refresh();
                working = process.PeakWorkingSet64;
            }
            catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception or ObjectDisposedException)
            {
                continue;
            }

            if (working > peak)
                peak = working;
        }

        return peak;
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
        private readonly record struct InboxPage(ParallelPage Page, long QueuedAt);

        private readonly BlockingCollection<InboxPage> _pages = new();

        private Exception? _failure;

        public Exception? Failure => Volatile.Read(ref _failure);

        public bool IsAddingCompleted => _pages.IsAddingCompleted;

        public void Add(ParallelPage page) => _pages.Add(new InboxPage(page, Stopwatch.GetTimestamp()));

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

        public bool TryTake(out ParallelPage page, out long queuedAt)
        {
            if (!_pages.TryTake(out var item))
            {
                page = default;
                queuedAt = 0;
                return false;
            }

            page = item.Page;
            queuedAt = item.QueuedAt;
            return true;
        }

        public bool TryTake(out ParallelPage page, out long queuedAt, int milliseconds)
        {
            if (!_pages.TryTake(out var item, milliseconds))
            {
                page = default;
                queuedAt = 0;
                return false;
            }

            page = item.Page;
            queuedAt = item.QueuedAt;
            return true;
        }

        public void Dispose() => _pages.Dispose();
    }

    private sealed class RunningRaster
    {
        public RunningRaster(Process process)
        {
            Process = process;
            Reader = new Thread(ReadOutput) { IsBackground = true };
            Reader.Start();
        }

        public int Index { get; private set; }

        public string Title { get; private set; } = "";

        public RasterRequest Request { get; private set; }

        public Process Process { get; }

        public Thread Reader { get; }

        public ManualResetEventSlim Done { get; } = new ManualResetEventSlim(false);

        public bool Busy { get; private set; }

        public bool SawDone { get; private set; }

        public bool Closed { get; private set; }

        public long SentAt { get; private set; }

        public Action<string>? Log { get; private set; }

        public void Assign(int index, string title, RasterRequest request, long sentAt, Action<string>? log)
        {
            Index = index;
            Title = title;
            Request = request;
            Log = log;
            SentAt = sentAt;
            SawDone = false;
            Busy = true;
            Done.Reset();
        }

        public void Release()
        {
            Busy = false;
            SawDone = false;
            SentAt = 0;
            Log = null;
            Done.Reset();
        }

        public void MarkDone()
        {
            var sentAt = SentAt;
            var page = Index;
            var log = Log;
            SentAt = 0;
            SawDone = true;
            Signal();
            if (sentAt == 0)
                return;

            LogIngestTiming(
                "page-done",
                IngestMilliseconds(sentAt) + " page=" + page.ToString(CultureInfo.InvariantCulture),
                log);
        }

        public void MarkClosed()
        {
            Closed = true;
            Signal();
        }

        private void ReadOutput()
        {
            try
            {
                while (true)
                {
                    var line = Process.StandardOutput.ReadLine();
                    if (line is null)
                    {
                        MarkClosed();
                        return;
                    }

                    if (string.Equals(line, "done", StringComparison.Ordinal))
                        MarkDone();
                }
            }
            catch (Exception)
            {
                MarkClosed();
            }
        }

        private void Signal()
        {
            try
            {
                Done.Set();
            }
            catch (ObjectDisposedException)
            {
            }
        }
    }

    private static RunningRaster StartRaster(
        string executable,
        string jobPath,
        string pagesDirectory,
        ParallelPage page,
        int index,
        List<string> createdTiffs,
        Action<RasterPage>? progress,
        Action<string>? log)
    {
        var running = StartProcess(executable, log);
        try
        {
            SendPage(running, jobPath, pagesDirectory, page, index, createdTiffs, progress, log);
            return running;
        }
        catch
        {
            KillWorker(running, log);
            throw;
        }
    }

    private static RunningRaster StartProcess(string executable, Action<string>? log)
    {
        var started = Stopwatch.GetTimestamp();
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
        };
        var process = Process.Start(start)
            ?? throw new InvalidOperationException("Raster process did not start.");
        var running = new RunningRaster(process);
        LogIngestTiming("worker-start", IngestMilliseconds(started), log);
        return running;
    }

    private static void SendPage(
        RunningRaster running,
        string jobPath,
        string pagesDirectory,
        ParallelPage page,
        int index,
        List<string> createdTiffs,
        Action<RasterPage>? progress,
        Action<string>? log)
    {
        var sentAt = Stopwatch.GetTimestamp();
        var sourcePage = page.Page;
        var title = page.Title ?? (page.PlanPageCount == 1
            ? page.Stem
            : page.Stem + "_p" + sourcePage.Number.ToString("000", CultureInfo.InvariantCulture));
        ReportRasterPage(progress, title, false, null);
        var resultPath = Path.GetTempFileName();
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
            running.Assign(index, title, request, sentAt, log);
            running.Process.StandardInput.WriteLine(RequestLine(request));
            running.Process.StandardInput.Flush();
        }
        catch
        {
            try
            {
                ReportRasterPage(progress, title, true, 1);
            }
            finally
            {
                DeleteCreated(new List<string> { resultPath });
            }

            throw;
        }
    }

    private static void KillWorker(RunningRaster running, Action<string>? log)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            try
            {
                var alive = false;
                try
                {
                    alive = !running.Process.HasExited;
                }
                catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                }

                if (!alive)
                    return;

                try
                {
                    running.Process.StandardInput.WriteLine();
                }
                catch (Exception error) when (error is InvalidOperationException or IOException or ObjectDisposedException)
                {
                }

                try
                {
                    running.Process.StandardInput.Close();
                }
                catch (Exception error) when (error is InvalidOperationException or IOException or ObjectDisposedException)
                {
                }

                var exited = false;
                try
                {
                    exited = running.Process.WaitForExit(TimeSpan.FromSeconds(3));
                }
                catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                }

                if (exited)
                    return;

                try
                {
                    running.Process.Kill(entireProcessTree: true);
                }
                catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                }

                try
                {
                    running.Process.WaitForExit(TimeSpan.FromSeconds(2));
                }
                catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                }
            }
            finally
            {
                try
                {
                    if (running.Reader.IsAlive)
                        running.Reader.Join(TimeSpan.FromSeconds(2));
                }
                catch (Exception error) when (error is ObjectDisposedException or ThreadStateException)
                {
                }

                try
                {
                    running.Process.Dispose();
                }
                catch (Exception error) when (error is InvalidOperationException or ObjectDisposedException)
                {
                }

                try
                {
                    running.Done.Dispose();
                }
                catch (ObjectDisposedException)
                {
                }
            }
        }
        finally
        {
            LogIngestTiming("kill-worker", IngestMilliseconds(started), log);
        }
    }

    private static PageRow FinishRaster(
        RunningRaster running,
        string jobPath,
        Action<RasterPage>? progress)
    {
        var code = 1;
        try
        {
            var resultPath = running.Request.ResultPath;
            var detail = File.Exists(resultPath) ? File.ReadAllText(resultPath).Trim() : "";
            if (!running.SawDone || !string.Equals(detail, "Palette", StringComparison.Ordinal))
            {
                var message = detail.Length == 0 || string.Equals(detail, "Palette", StringComparison.Ordinal)
                    ? "Raster process failed."
                    : detail;
                throw new InvalidOperationException(message);
            }

            var row = PageRowFor(
                jobPath,
                running.Request.SourcePath,
                running.Request.Page,
                running.Title,
                running.Request.TiffPath,
                detail);
            code = 0;
            return row;
        }
        finally
        {
            DeleteCreated(new List<string> { running.Request.ResultPath });
            ReportRasterPage(progress, running.Title, true, code);
        }
    }
}
