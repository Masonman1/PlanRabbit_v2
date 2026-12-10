using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Workbench.Data;

public static partial class Ingest
{
    public readonly record struct RasterPage(string Title, bool Ended, int? ExitCode);

    public static Action<RasterPage>? RasterProgress { get; set; }

    private static List<PageRow> WriteStride(
        string jobPath,
        IReadOnlyList<string> sources,
        List<string> createdTiffs,
        Action<RasterPage>? progress,
        Action<string>? log)
    {
        var paths = CheckedSources(sources);
        var stems = SourceStems(paths);
        var degree = Environment.ProcessorCount - 1;
        if (degree < 1)
            degree = 1;

        var executable = RasterExecutable();
        var pagesDirectory = Path.Combine(jobPath, "pages");
        var workers = new StrideRaster?[degree];
        try
        {
            for (var worker = 0; worker < degree; worker++)
                workers[worker] = StartProcess(
                    executable,
                    worker,
                    degree,
                    jobPath,
                    paths,
                    stems,
                    pagesDirectory,
                    createdTiffs,
                    progress,
                    log);

            LogIngestTiming(
                "dispatch",
                "workers="
                + degree.ToString(CultureInfo.InvariantCulture)
                + " stride="
                + degree.ToString(CultureInfo.InvariantCulture),
                log);

            for (var worker = 0; worker < degree; worker++)
            {
                var running = workers[worker]
                    ?? throw new InvalidOperationException("Raster process did not start.");
                JoinWorker(running);
            }

            return RowsFrom(workers, jobPath, paths, degree);
        }
        finally
        {
            ReleaseWorkers(workers, log);
        }
    }

    private static string[] CheckedSources(IReadOnlyList<string> sources)
    {
        if (sources.Count == 0)
            throw new ArgumentException("Source path is blank.");

        var paths = new string[sources.Count];
        for (var index = 0; index < sources.Count; index++)
        {
            if (string.IsNullOrWhiteSpace(sources[index]))
                throw new ArgumentException("Source path is blank.");

            var full = Path.GetFullPath(sources[index]);
            if (full.IndexOf('\t') >= 0 || full.IndexOf('\n') >= 0 || full.IndexOf('\r') >= 0)
                throw new ArgumentException("Source path is not valid.");

            if (!File.Exists(full))
                throw new FileNotFoundException("Source PDF was not found.", full);

            paths[index] = full;
        }

        return paths;
    }

    private static string[] SourceStems(string[] paths)
    {
        var stems = new string[paths.Length];
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < paths.Length; index++)
        {
            var stem = FileNameSanitizer.Sanitize(Path.GetFileNameWithoutExtension(paths[index]));
            var unique = stem;
            var suffix = 2;
            while (!used.Add(unique))
            {
                unique = stem + "_" + suffix.ToString(CultureInfo.InvariantCulture);
                suffix++;
            }

            stems[index] = unique;
        }

        return stems;
    }

    private static List<PageRow> RowsFrom(StrideRaster?[] workers, string jobPath, string[] sources, int degree)
    {
        int? count = null;
        var finished = new List<FinishedPage>();
        for (var worker = 0; worker < workers.Length; worker++)
        {
            var running = workers[worker]
                ?? throw new InvalidOperationException("Raster process did not start.");
            if (running.Failure.Length > 0)
                throw new InvalidOperationException(running.Failure);

            if (running.Process.ExitCode != 0 || !running.HasCount)
            {
                throw new InvalidOperationException(
                    "Raster process failed. exit="
                    + running.Process.ExitCode.ToString(CultureInfo.InvariantCulture));
            }

            if (count is null)
                count = running.Count;
            else if (running.Count != count.Value)
                throw new InvalidOperationException("Raster process failed.");

            var sent = running.CopyFinished();
            for (var index = 0; index < sent.Length; index++)
            {
                var page = sent[index];
                if (page.Index < 0 || page.Index % degree != worker)
                    throw new InvalidOperationException("Raster process failed.");

                if (!KnownSource(sources, page.SourcePath) || !File.Exists(page.TiffPath))
                    throw new InvalidOperationException("Raster process failed.");

                finished.Add(page);
            }
        }

        if (count is null || count.Value < 1 || finished.Count != count.Value)
            throw new InvalidOperationException(count is null || count.Value < 1
                ? "PDF has no pages."
                : "Raster process failed.");

        var rows = new PageRow[count.Value];
        var filled = new bool[count.Value];
        for (var index = 0; index < finished.Count; index++)
        {
            var page = finished[index];
            if (page.Index >= count.Value || filled[page.Index])
                throw new InvalidOperationException("Raster process failed.");

            rows[page.Index] = PageRowFor(
                jobPath,
                page.SourcePath,
                page.SourcePageIndex,
                page.Title,
                page.TiffPath,
                page.PixelWidth,
                page.PixelHeight,
                page.Photometric);
            filled[page.Index] = true;
        }

        var ordered = new List<PageRow>(count.Value);
        for (var index = 0; index < count.Value; index++)
        {
            if (!filled[index])
                throw new InvalidOperationException("Raster process failed.");

            ordered.Add(rows[index]);
        }

        return ordered;
    }

    private static bool KnownSource(string[] sources, string sourcePath)
    {
        for (var index = 0; index < sources.Length; index++)
        {
            if (string.Equals(sources[index], sourcePath, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static void ReportRasterPage(Action<RasterPage>? progress, string title, bool ended, int? exitCode)
    {
        progress?.Invoke(new RasterPage(title, ended, exitCode));
    }

    private static StrideRaster StartProcess(
        string executable,
        int worker,
        int degree,
        string jobPath,
        string[] sources,
        string[] stems,
        string pagesDirectory,
        List<string> createdTiffs,
        Action<RasterPage>? progress,
        Action<string>? log)
    {
        var started = Stopwatch.GetTimestamp();
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
        };
        start.ArgumentList.Add(worker.ToString(CultureInfo.InvariantCulture));
        start.ArgumentList.Add(degree.ToString(CultureInfo.InvariantCulture));
        start.ArgumentList.Add(jobPath);
        for (var index = 0; index < sources.Length; index++)
        {
            start.ArgumentList.Add(sources[index]);
            start.ArgumentList.Add(stems[index]);
        }

        var process = Process.Start(start)
            ?? throw new InvalidOperationException("Raster process did not start.");
        var running = new StrideRaster(process, pagesDirectory, createdTiffs, progress, log);
        CloseInput(running);
        LogIngestTiming("worker-start", IngestMilliseconds(started), log);
        return running;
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
            if (StillAlive(running))
                KillWorker(running, log);
            else
                DisposeWorker(running);
        }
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

    private sealed class FinishedPage
    {
        public FinishedPage(
            int index,
            string title,
            string sourcePath,
            int sourcePageIndex,
            string tiffPath,
            int pixelWidth,
            int pixelHeight,
            string photometric)
        {
            Index = index;
            Title = title;
            SourcePath = sourcePath;
            SourcePageIndex = sourcePageIndex;
            TiffPath = tiffPath;
            PixelWidth = pixelWidth;
            PixelHeight = pixelHeight;
            Photometric = photometric;
        }

        public int Index { get; }

        public string Title { get; }

        public string SourcePath { get; }

        public int SourcePageIndex { get; }

        public string TiffPath { get; }

        public int PixelWidth { get; }

        public int PixelHeight { get; }

        public string Photometric { get; }
    }

    private sealed class StrideRaster
    {
        private readonly object _gate = new();

        private readonly List<FinishedPage> _finished = new();

        private readonly string _pagesDirectory;

        private readonly List<string> _createdTiffs;

        private int _count;

        private bool _hasCount;

        private string _failure = "";

        public StrideRaster(
            Process process,
            string pagesDirectory,
            List<string> createdTiffs,
            Action<RasterPage>? progress,
            Action<string>? log)
        {
            Process = process;
            _pagesDirectory = pagesDirectory;
            _createdTiffs = createdTiffs;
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

        public bool HasCount
        {
            get
            {
                lock (_gate)
                    return _hasCount;
            }
        }

        public int Count
        {
            get
            {
                lock (_gate)
                    return _count;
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

        public FinishedPage[] CopyFinished()
        {
            lock (_gate)
                return _finished.ToArray();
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

                    if (IsIngestTimingLine(line))
                    {
                        RelayIngestTiming(line, Log);
                        continue;
                    }

                    if (!AcceptLine(line))
                        NoteFailure("Raster process wrote an unexpected line.");
                }
            }
            catch (Exception)
            {
                NoteFailure("Raster process output closed.");
            }
        }

        private bool AcceptLine(string line)
        {
            if (TryHead(line, "raster-count", out var countText))
                return NoteCount(countText);

            if (TryHead(line, "raster-file", out var filePath))
                return NoteFile(filePath);

            if (TryHead(line, "raster-start", out var startText))
                return NoteStart(startText);

            if (TryHead(line, "raster-done", out var doneText))
                return NoteDone(doneText);

            if (TryHead(line, "raster-fail", out var failText))
            {
                NoteFailure(failText.Length == 0 ? "Raster process failed." : failText);
                return true;
            }

            return false;
        }

        private bool NoteCount(string text)
        {
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) || count < 0)
                return false;

            lock (_gate)
            {
                if (_hasCount && _count != count)
                {
                    if (_failure.Length == 0)
                        _failure = "Raster process failed.";

                    return true;
                }

                _count = count;
                _hasCount = true;
            }

            return true;
        }

        private bool NoteFile(string path)
        {
            if (!IsPageFile(_pagesDirectory, path))
                return false;

            var full = Path.GetFullPath(path);
            lock (_createdTiffs)
                _createdTiffs.Add(full);

            return true;
        }

        private bool NoteStart(string text)
        {
            var fields = text.Split('\t', 2);
            if (fields.Length != 2)
                return false;

            if (!int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                return false;

            ReportRasterPage(Progress, fields[1], false, null);
            return true;
        }

        private bool NoteDone(string text)
        {
            var fields = text.Split('\t');
            if (fields.Length != 8)
                return false;

            if (!int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var index)
                || !int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var pageNumber)
                || !int.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var pixelWidth)
                || !int.TryParse(fields[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var pixelHeight))
                return false;

            var page = new FinishedPage(
                index,
                fields[5],
                fields[6],
                pageNumber,
                fields[7],
                pixelWidth,
                pixelHeight,
                fields[4]);
            lock (_gate)
            {
                for (var slot = 0; slot < _finished.Count; slot++)
                {
                    if (_finished[slot].Index != page.Index)
                        continue;

                    if (_failure.Length == 0)
                        _failure = "Raster process completed an extra page.";

                    return true;
                }

                _finished.Add(page);
            }

            var code = string.Equals(page.Photometric, "Palette", StringComparison.Ordinal) ? 0 : 1;
            ReportRasterPage(Progress, page.Title, true, code);
            return true;
        }

        private void NoteFailure(string message)
        {
            lock (_gate)
            {
                if (_failure.Length == 0)
                    _failure = message;
            }
        }

        private static bool TryHead(string line, string head, out string rest)
        {
            var prefix = head + "\t";
            if (!line.StartsWith(prefix, StringComparison.Ordinal))
            {
                rest = "";
                return false;
            }

            rest = line.Substring(prefix.Length);
            return true;
        }

        private static bool IsPageFile(string pagesDirectory, string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return false;

            string full;
            try
            {
                full = Path.GetFullPath(path);
            }
            catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
            {
                return false;
            }

            var directory = Path.GetDirectoryName(full);
            var pages = Path.GetFullPath(pagesDirectory);
            return directory is not null
                && string.Equals(directory, pages, StringComparison.OrdinalIgnoreCase)
                && full.EndsWith(".tif", StringComparison.OrdinalIgnoreCase);
        }
    }
}
