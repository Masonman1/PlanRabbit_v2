using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using Workbench.Data;

namespace Workbench.Editor;

public partial class AddPages : Window
{
    private readonly ObservableCollection<string> _pdfs = new();

    private readonly string _jobPath;

    private bool _running;

    private bool _blankChosen;

    private string _blankName = "";

    private double _blankWidth;

    private double _blankHeight;

    private Ingest.BlankScale? _blankScale;

    public AddPages(JobSession session)
    {
        InitializeComponent();
        PdfList.ItemsSource = _pdfs;
        _jobPath = "";
        if (session is null || session.Phase != JobSession.State.Open)
            return;

        _jobPath = session.Folder;
    }

    public string Folder { get; private set; } = "";

    public IReadOnlyList<string> Pdfs { get; private set; } = Array.Empty<string>();

    public static bool JobReady(JobSession session)
    {
        if (session is null || session.Phase != JobSession.State.Open)
            return false;

        while (true)
        {
            try
            {
                var path = session.Folder;
                if (string.IsNullOrWhiteSpace(path))
                    return false;

                JobFolder.Open(path);
                return true;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                var owner = Application.Current?.MainWindow;
                if (ExternalFault.Show(owner, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_running)
            e.Cancel = true;

        base.OnClosing(e);
    }

    private void AddPdfClick(object sender, RoutedEventArgs e)
    {
        if (_running)
            return;

        if (_blankChosen)
        {
            Refusal.Text = "Add Pages accepts PDFs or one blank sheet.";
            return;
        }

        var dialog = new OpenFileDialog
        {
            Filter = "PDF|*.pdf",
            Multiselect = true,
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true)
            return;

        foreach (var fileName in dialog.FileNames)
            AddPdf(fileName);
    }

    private void AddPdf(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return;

        if (!JobStore.TryCanonical(fileName, out var full))
            return;

        if (!full.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            return;

        if (_pdfs.Any(path => path.Equals(full, StringComparison.OrdinalIgnoreCase)))
            return;

        _pdfs.Add(full);
        Refusal.Text = "";
    }

    private void BlankClick(object sender, RoutedEventArgs e)
    {
        if (_running)
            return;

        if (_pdfs.Count > 0 && !_blankChosen)
        {
            Refusal.Text = "Add Pages accepts PDFs or one blank sheet.";
            return;
        }

        var dialog = new BlankPage
        {
            Owner = this
        };
        if (dialog.ShowDialog() != true)
            return;

        _blankChosen = true;
        _blankName = dialog.PageName;
        _blankWidth = dialog.WidthInches;
        _blankHeight = dialog.HeightInches;
        _blankScale = dialog.Scale;
        _pdfs.Clear();
        _pdfs.Add(_blankName);
        Refusal.Text = "";
    }

    private void AcceptClick(object sender, RoutedEventArgs e)
    {
        if (_running)
            return;

        if (_pdfs.Count == 0 && !_blankChosen)
        {
            Refusal.Text = "Add at least one PDF.";
            return;
        }

        if (!CompleteJob(_jobPath))
        {
            Refusal.Text = "Incomplete job folder is refused.";
            return;
        }

        if (!_blankChosen)
        {
            Folder = _jobPath;
            Pdfs = _pdfs.ToList();
            DialogResult = true;
            return;
        }

        _running = true;
        Refusal.Text = "";
        var blankName = _blankName;
        var blankWidth = _blankWidth;
        var blankHeight = _blankHeight;
        var blankScale = _blankScale;
        var jobPath = _jobPath;
        while (true)
        {
            try
            {
                Task.Run(() => Write(jobPath, blankName, blankWidth, blankHeight, blankScale));
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                _running = false;
                break;
            }
            catch (Exception error)
            {
                _running = false;
                Refusal.Text = error.Message;
                break;
            }
        }
    }

    private void Write(
        string jobPath,
        string blankName,
        double blankWidth,
        double blankHeight,
        Ingest.BlankScale? blankScale)
    {
        while (true)
        {
            try
            {
                Ingest.BlankPage(jobPath, blankName, blankWidth, blankHeight, blankScale);
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                var again = false;
                if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                {
                    var cause = error.Message;
                    Dispatcher.Invoke(() =>
                    {
                        again = ExternalFault.Show(this, cause, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry;
                        if (!again)
                            _running = false;
                    });
                }
                else
                    _running = false;

                if (again)
                    continue;

                return;
            }
            catch (Exception error)
            {
                Report(error.Message);
                return;
            }
        }

        CloseOk();
    }

    private void Report(string message)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            _running = false;
            return;
        }

        Dispatcher.Invoke(() =>
        {
            _running = false;
            Refusal.Text = message;
        });
    }

    private void CloseOk()
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            _running = false;
            return;
        }

        Dispatcher.Invoke(() =>
        {
            _running = false;
            DialogResult = true;
        });
    }

    private static bool CompleteJob(string path)
    {
        try
        {
            JobFolder.Open(path);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
