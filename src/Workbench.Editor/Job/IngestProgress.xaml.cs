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

public partial class IngestProgress : Window
{
    private readonly string _folder;

    private readonly List<string> _pdfs;

    private readonly bool _deleteNewFolder;

    private readonly ObservableCollection<PageLine> _rows = new();

    private readonly Stopwatch _elapsed = new();

    private bool _started;

    private bool _finished;

    private bool _failed;

    private bool _accepted;

    public IngestProgress(string folder, IReadOnlyList<string> pdfs, bool deleteNewFolder)
    {
        InitializeComponent();
        _folder = folder;
        _pdfs = pdfs.ToList();
        _deleteNewFolder = deleteNewFolder;
        PageGrid.ItemsSource = _rows;
        Loaded += (_, _) => BeginImport();
    }

    private void BeginImport()
    {
        if (_started)
            return;

        _started = true;
        try
        {
            Task.Run(Import);
        }
        catch (Exception)
        {
            if (_deleteNewFolder)
                MainWindow.DeleteNewFolder(_folder);

            Finish(true);
        }
    }

    private void Import()
    {
        _elapsed.Start();
        var failed = false;
        Ingest.RasterProgress = ReceiveRaster;
        try
        {
            try
            {
                Ingest.Import(_folder, _pdfs, ShowPhase);
            }
            catch (Exception)
            {
                failed = true;
                if (_deleteNewFolder)
                    MainWindow.DeleteNewFolder(_folder);
            }

            try
            {
                Dispatcher.Invoke(() => Finish(failed));
            }
            catch (InvalidOperationException)
            {
            }
        }
        finally
        {
            Ingest.RasterProgress = null;
        }
    }

    private void ShowPhase(string text)
    {
        try
        {
            Dispatcher.Invoke(() =>
            {
                if (_finished)
                    return;

                CompleteLine.Text = text;
            });
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void ReceiveRaster(Ingest.RasterPage page)
    {
        var time = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
        try
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() => ApplyRaster(page, time)));
        }
        catch (InvalidOperationException)
        {
        }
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

    private void Finish(bool importFailed)
    {
        _elapsed.Stop();
        _failed = importFailed || PageFailed();
        _finished = true;
        CompleteLine.Text = CompleteText();
        if (_failed)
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
        var line = _failed ? "job complete - with errors" : "job complete - no errors";
        var seconds = _elapsed.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);
        return line + " (" + seconds + " s)";
    }

    private void AcceptClick(object sender, RoutedEventArgs e)
    {
        if (!_finished)
            return;

        _accepted = true;
        DialogResult = !_failed;
    }

    private void WindowClosing(object sender, CancelEventArgs e)
    {
        if (!_accepted)
            e.Cancel = true;
    }

    private void ViewLogClick(object sender, RoutedEventArgs e)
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
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or Win32Exception)
        {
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

        if (_finished)
        {
            text.Append(CompleteText());
            text.Append('\n');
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
