using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using Workbench.Data;

namespace Workbench.Editor;

public partial class IngestProgress : Window
{
    private readonly string _folder;

    private readonly List<string> _pdfs;

    private readonly ObservableCollection<PageLine> _rows = new();

    private bool _started;

    private bool _finished;

    private bool _failed;

    private bool _accepted;

    public IngestProgress(string folder, IReadOnlyList<string> pdfs)
    {
        InitializeComponent();
        _folder = folder;
        _pdfs = pdfs.ToList();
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
            MainWindow.DeleteNewFolder(_folder);
            Finish(true);
        }
    }

    private void Import()
    {
        var failed = false;
        try
        {
            Ingest.Import(_folder, _pdfs, OnPage);
        }
        catch (Exception)
        {
            failed = true;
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

    private void OnPage(string message)
    {
        try
        {
            Dispatcher.Invoke(() => ApplyMessage(message));
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void ApplyMessage(string message)
    {
        if (TryPageStart(message, out var name, out var time))
        {
            _rows.Add(new PageLine(name, time));
            return;
        }

        if (!TryPageEnd(message, out name, out time, out var status))
            return;

        PageLine? row = null;
        foreach (var candidate in _rows)
        {
            if (!string.Equals(candidate.Name, name, StringComparison.Ordinal) || candidate.End.Length != 0)
                continue;

            row = candidate;
            break;
        }

        if (row is null)
        {
            row = new PageLine(name, "");
            _rows.Add(row);
        }

        row.End = time;
        row.Status = status;
    }

    private void Finish(bool importFailed)
    {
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
        return _failed ? "job complete - with errors" : "job complete - no errors";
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

    private static bool TryPageStart(string message, out string name, out string time)
    {
        name = "";
        time = "";
        const string marker = " start ";
        var split = message.LastIndexOf(marker, StringComparison.Ordinal);
        if (split < 0)
            return false;

        time = message[(split + marker.Length)..];
        if (!IsClock(time))
            return false;

        name = message[..split];
        return true;
    }

    private static bool TryPageEnd(string message, out string name, out string time, out string status)
    {
        name = "";
        time = "";
        status = "";
        const string exitMarker = " exit ";
        var exitAt = message.LastIndexOf(exitMarker, StringComparison.Ordinal);
        if (exitAt < 0)
            return false;

        status = message[(exitAt + exitMarker.Length)..];
        var head = message[..exitAt];
        const string endMarker = " end ";
        var endAt = head.LastIndexOf(endMarker, StringComparison.Ordinal);
        if (endAt < 0)
            return false;

        time = head[(endAt + endMarker.Length)..];
        if (!IsClock(time))
            return false;

        name = head[..endAt];
        return true;
    }

    private static bool IsClock(string value)
    {
        return DateTime.TryParseExact(
            value,
            "HH:mm:ss.fff",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out _);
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
