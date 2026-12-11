using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Workbench.Data;

namespace Workbench.Editor;

public readonly struct IngestOutcome
{
    private IngestOutcome(Kind kind, string message)
    {
        Value = kind;
        Message = message;
    }

    public enum Kind
    {
        Success,
        Failure,
        Cancelled
    }

    public Kind Value { get; }

    public string Message { get; }

    public static IngestOutcome Success => new(Kind.Success, "");

    public static IngestOutcome Cancelled => new(Kind.Cancelled, "");

    public static IngestOutcome Failure(string message) => new(Kind.Failure, message ?? "");
}

public partial class IngestProgress : Window
{
    private readonly string _folder;

    private readonly List<string> _pdfs;

    private readonly ObservableCollection<PageLine> _rows = new();

    private readonly Stopwatch _elapsed = new();

    private readonly List<string> _timings = new();

    private IngestOutcome? _outcome;

    public IngestProgress(string folder, IReadOnlyList<string> pdfs)
    {
        InitializeComponent();
        _folder = folder;
        _pdfs = pdfs.ToList();
        PageGrid.ItemsSource = _rows;
        Loaded += BeginImport;
    }

    public IngestOutcome Outcome => _outcome ?? IngestOutcome.Cancelled;

    private void BeginImport(object sender, RoutedEventArgs e)
    {
        Loaded -= BeginImport;
        while (true)
        {
            try
            {
                Task.Run(Import);
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                _elapsed.Stop();
                _outcome = IngestOutcome.Cancelled;
                OkButton.IsEnabled = true;
                break;
            }
            catch (Exception error)
            {
                Finish(error.Message);
                break;
            }
        }
    }

    private void Import()
    {
        _elapsed.Start();
        string? error = null;
        Ingest.RasterProgress = ReceiveRaster;
        try
        {
            while (true)
            {
                try
                {
                    error = Ingest.Import(_folder, _pdfs, NoteTiming);
                    break;
                }
                catch (Exception ex) when (ExternalFault.Is(ex))
                {
                    var again = false;
                    if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                    {
                        var cause = ex.Message;
                        Dispatcher.Invoke(() =>
                        {
                            again = ExternalFault.Show(this, cause, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry;
                        });
                    }

                    if (again)
                    {
                        error = null;
                        continue;
                    }

                    if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                    {
                        Dispatcher.Invoke(() =>
                        {
                            _elapsed.Stop();
                            _outcome = IngestOutcome.Cancelled;
                            OkButton.IsEnabled = true;
                        });
                    }

                    return;
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    break;
                }
            }

            if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
            {
                var message = error;
                Dispatcher.Invoke(() => Finish(message));
            }
        }
        finally
        {
            Ingest.RasterProgress = null;
        }
    }

    private void NoteTiming(string line)
    {
        lock (_timings)
            _timings.Add(line);
    }

    private void ReceiveRaster(Ingest.RasterPage page)
    {
        var time = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
            return;

        Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() => ApplyRaster(page, time)));
    }

    private void ApplyRaster(Ingest.RasterPage page, string time)
    {
        if (!page.Ended)
        {
            _rows.Add(new PageLine(page.Title, time));
            return;
        }

        PageLine? row = null;
        foreach (var candidate in _rows)
        {
            if (!string.Equals(candidate.Name, page.Title, StringComparison.Ordinal) || candidate.End.Length != 0)
                continue;

            row = candidate;
            break;
        }

        if (row is null)
        {
            row = new PageLine(page.Title, "");
            _rows.Add(row);
        }

        row.End = time;
        row.Status = page.ExitCode?.ToString(CultureInfo.InvariantCulture) ?? "none";
    }

    private void Finish(string? error)
    {
        _elapsed.Stop();
        IngestOutcome outcome;
        if (error is not null || PageFailed())
        {
            var message = string.IsNullOrWhiteSpace(error) ? "job complete - with errors" : error;
            outcome = IngestOutcome.Failure(message);
        }
        else
        {
            outcome = IngestOutcome.Success;
        }

        _outcome = outcome;
        CompleteLine.Text = CompleteText();
        if (outcome.Value == IngestOutcome.Kind.Failure)
        {
            CompleteLine.Foreground = Brushes.Red;
            CompleteLine.FontWeight = FontWeights.Bold;
        }

        OkButton.IsEnabled = true;
    }

    private bool PageFailed()
    {
        foreach (var row in _rows)
        {
            if (!string.Equals(row.Status, "0", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private string CompleteText()
    {
        var line = _outcome is { Value: IngestOutcome.Kind.Failure }
            ? "job complete - with errors"
            : "job complete - no errors";
        var seconds = _elapsed.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);
        return line + " (" + seconds + " s)";
    }

    private void AcceptClick(object sender, RoutedEventArgs e)
    {
        if (_outcome is null)
            return;

        DialogResult = true;
    }

    private void WindowClosing(object sender, CancelEventArgs e)
    {
        if (DialogResult != true)
            e.Cancel = true;
    }

    private void ViewLogClick(object sender, RoutedEventArgs e)
    {
        while (true)
        {
            try
            {
                var path = Path.Combine(
                    Path.GetTempPath(),
                    "planrabbit-ingest-"
                    + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)
                    + ".txt");
                File.WriteAllText(path, LogText());
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                break;
            }
            catch (Exception error) when ((error is IOException or InvalidOperationException or Win32Exception) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                break;
            }
            catch (Exception error) when (error is IOException or InvalidOperationException or Win32Exception)
            {
                break;
            }
        }
    }

    private string LogText()
    {
        var text = new StringBuilder();
        foreach (var row in _rows)
        {
            text.Append(row.Name);
            text.Append('\t');
            text.Append(row.Start);
            text.Append('\t');
            text.Append(row.End);
            text.Append('\t');
            text.Append(row.Status);
            text.Append('\n');
        }

        if (_outcome is not null)
        {
            text.Append(CompleteText());
            text.Append('\n');
        }

        lock (_timings)
        {
            foreach (var line in _timings)
            {
                text.Append(line);
                text.Append('\n');
            }
        }

        return text.ToString();
    }

    private sealed class PageLine : INotifyPropertyChanged
    {
        private string _end;

        private string _status;

        public PageLine(string name, string start)
        {
            Name = name;
            Start = start;
            _end = "";
            _status = "";
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Name { get; }

        public string Start { get; }

        public string End
        {
            get => _end;
            set
            {
                if (string.Equals(_end, value, StringComparison.Ordinal))
                    return;

                _end = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(End)));
            }
        }

        public string Status
        {
            get => _status;
            set
            {
                if (string.Equals(_status, value, StringComparison.Ordinal))
                    return;

                _status = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Status)));
            }
        }
    }
}
