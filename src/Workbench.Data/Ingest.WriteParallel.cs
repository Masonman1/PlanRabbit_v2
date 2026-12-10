using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Workbench.Data;

public static partial class Ingest
{
    public readonly record struct RasterPage(string Title, bool Ended, int? ExitCode);

    public static Action<RasterPage>? RasterProgress { get; set; }

    private readonly record struct ParallelPage(
        string SourcePath,
        string? Title,
        string Stem,
        int PlanPageCount,
        SourcePage Page);

    private static List<PageRow> WriteStride(
        string jobPath,
        string pagesDirectory,
        IReadOnlyList<ParallelPage> pages,
        List<string> createdTiffs,
        Action<RasterPage>? progress,
        Action<string>? log)
    {
        if (pages.Count == 0)
            return new List<PageRow>();

        var degree = Environment.ProcessorCount - 1;
        if (degree < 1)
            degree = 1;

        var executable = RasterExecutable();
        var workers = new StrideRaster?[degree];
        try
        {
            for (var worker = 0; worker < degree; worker++)
                workers[worker] = StartProcess(executable, progress, log);

            LogIngestTiming(
                "dispatch",
                "workers="
                + degree.ToString(CultureInfo.InvariantCulture)
                + " pages="
                + pages.Count.ToString(CultureInfo.InvariantCulture)
                + " stride="
                + degree.ToString(CultureInfo.InvariantCulture),
                log);

            for (var index = 0; index < pages.Count; index++)
            {
                var running = workers[index % degree]
                    ?? throw new InvalidOperationException("Raster process did not start.");
                SendPage(running, jobPath, pagesDirectory, pages[index], index, createdTiffs, progress);
            }

            for (var worker = 0; worker < degree; worker++)
            {
                var running = workers[worker]
                    ?? throw new InvalidOperationException("Raster process did not start.");
                CloseInput(running);
            }

            for (var worker = 0; worker < degree; worker++)
            {
                var running = workers[worker]
                    ?? throw new InvalidOperationException("Raster process did not start.");
                JoinWorker(running);
            }

            return RowsFrom(workers, jobPath, pages.Count);
        }
        finally
        {
            ReleaseWorkers(workers, log);
        }
    }

    private static List<PageRow> RowsFrom(StrideRaster?[] workers, string jobPath, int pageCount)
    {
        var rows = new PageRow[pageCount];
        var filled = new bool[pageCount];
        for (var worker = 0; worker < workers.Length; worker++)
        {
            var running = workers[worker]
                ?? throw new InvalidOperationException("Raster process did not start.");
            if (running.Failure.Length > 0)
                throw new InvalidOperationException(running.Failure);

            var sent = running.CopySent();
            if (running.Process.ExitCode != 0 || running.Completed != sent.Length)
            {
                throw new InvalidOperationException(
                    "Raster process failed. exit="
                    + running.Process.ExitCode.ToString(CultureInfo.InvariantCulture));
            }

            for (var index = 0; index < sent.Length; index++)
            {
                var page = sent[index];
                if (!string.Equals(page.Detail, "Palette", StringComparison.Ordinal))
                {
                    var message = page.Detail.Length == 0
                        ? "Raster process failed."
                        : page.Detail;
                    throw new InvalidOperationException(message);
                }

                if (page.Index < 0 || page.Index >= pageCount || filled[page.Index])
                    throw new InvalidOperationException("Raster process failed.");

                rows[page.Index] = PageRowFor(
                    jobPath,
                    page.Request.SourcePath,
                    page.Request.Page,
                    page.Title,
                    page.Request.TiffPath,
                    page.Detail);
                filled[page.Index] = true;
            }
        }

        var ordered = new List<PageRow>(pageCount);
        for (var index = 0; index < pageCount; index++)
        {
            if (!filled[index])
                throw new InvalidOperationException("Raster process failed.");

            ordered.Add(rows[index]);
        }

        return ordered;
    }

    private static void ReportRasterPage(Action<RasterPage>? progress, string title, bool ended, int? exitCode)
    {
        progress?.Invoke(new RasterPage(title, ended, exitCode));
    }

    private static StrideRaster StartProcess(string executable, Action<RasterPage>? progress, Action<string>? log)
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
        var running = new StrideRaster(process, progress, log);
        LogIngestTiming("worker-start", IngestMilliseconds(started), log);
        return running;
    }

    private static void SendPage(
        StrideRaster running,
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
        try
        {
            string tiffPath;
            lock (TiffNames)
            {
                tiffPath = TiffPath(pagesDirectory, FileNameSanitizer.Sanitize(title));
                createdTiffs.Add(tiffPath);
                File.WriteAllBytes(tiffPath, Array.Empty<byte>());
            }

            var request = new RasterRequest(jobPath, page.SourcePath, sourcePage, tiffPath, resultPath, index);
            running.Add(new SentPage(index, title, request));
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

    private static void CloseInput(StrideRaster running)
    {
        try
        {
            running.Process.StandardInput.Close();
        }
        catch (Exception error) when (error is InvalidOperationException or IOException or ObjectDisposedException)
        {
        }
    }

    private static void JoinWorker(StrideRaster running)
    {
        running.Process.WaitForExit();
        if (running.Reader.IsAlive)
            running.Reader.Join();
    }

    private static void ReleaseWorkers(StrideRaster?[] workers, Action<string>? log)
    {
        for (var index = 0; index < workers.Length; index++)
        {
            var running = workers[index];
            if (running is null || running.Released)
                continue;

            running.Released = true;
            DeleteSentResults(running);
            if (StillAlive(running))
                KillWorker(running, log);
            else
                DisposeWorker(running);
        }
    }

    private static void DeleteSentResults(StrideRaster running)
    {
        var sent = running.CopySent();
        var paths = new List<string>(sent.Length);
        for (var index = 0; index < sent.Length; index++)
            paths.Add(sent[index].Request.ResultPath);

        DeleteCreated(paths);
    }

    private static bool StillAlive(StrideRaster running)
    {
        try
        {
            return !running.Process.HasExited;
        }
        catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private static void KillWorker(StrideRaster running, Action<string>? log)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            try
            {
                CloseInput(running);
                var exited = false;
                try
                {
                    exited = running.Process.WaitForExit(TimeSpan.FromSeconds(3));
                }
                catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                }

                if (!exited)
                {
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
            }
            finally
            {
                DisposeWorker(running);
            }
        }
        finally
        {
            LogIngestTiming("kill-worker", IngestMilliseconds(started), log);
        }
    }

    private static void DisposeWorker(StrideRaster running)
    {
        if (running.Disposed)
            return;

        running.Disposed = true;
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
    }

    private sealed class SentPage
    {
        public SentPage(int index, string title, RasterRequest request)
        {
            Index = index;
            Title = title;
            Request = request;
        }

        public int Index { get; }

        public string Title { get; }

        public RasterRequest Request { get; }

        public string Detail { get; set; } = "";
    }

    private sealed class StrideRaster
    {
        private readonly object _gate = new();

        private readonly List<SentPage> _sent = new();

        private int _completed;

        private string _failure = "";

        public StrideRaster(Process process, Action<RasterPage>? progress, Action<string>? log)
        {
            Process = process;
            Progress = progress;
            Log = log;
            Reader = new Thread(ReadOutput) { IsBackground = true };
            Reader.Start();
        }

        public Process Process { get; }

        public Thread Reader { get; }

        public Action<RasterPage>? Progress { get; }

        public Action<string>? Log { get; }

        public bool Released { get; set; }

        public bool Disposed { get; set; }

        public int Completed
        {
            get
            {
                lock (_gate)
                    return _completed;
            }
        }

        public string Failure
        {
            get
            {
                lock (_gate)
                    return _failure;
            }
        }

        public void Add(SentPage page)
        {
            lock (_gate)
                _sent.Add(page);
        }

        public SentPage[] CopySent()
        {
            lock (_gate)
                return _sent.ToArray();
        }

        private void ReadOutput()
        {
            try
            {
                while (true)
                {
                    var line = Process.StandardOutput.ReadLine();
                    if (line is null)
                        return;

                    if (string.Equals(line, "done", StringComparison.Ordinal))
                        MarkDone();
                    else if (IsIngestTimingLine(line))
                        RelayIngestTiming(line, Log);
                }
            }
            catch (Exception)
            {
                lock (_gate)
                {
                    if (_failure.Length == 0)
                        _failure = "Raster process output closed.";
                }
            }
        }

        private void MarkDone()
        {
            SentPage page;
            lock (_gate)
            {
                if (_completed >= _sent.Count)
                {
                    if (_failure.Length == 0)
                        _failure = "Raster process completed an extra page.";

                    return;
                }

                page = _sent[_completed];
                _completed++;
            }

            var detail = "";
            try
            {
                if (File.Exists(page.Request.ResultPath))
                    detail = File.ReadAllText(page.Request.ResultPath).Trim();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                detail = error.Message;
            }

            page.Detail = detail;
            var code = string.Equals(detail, "Palette", StringComparison.Ordinal) ? 0 : 1;
            ReportRasterPage(Progress, page.Title, true, code);
        }
    }
}
