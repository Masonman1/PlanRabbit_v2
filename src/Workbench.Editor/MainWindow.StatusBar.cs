using System.IO;
using System.Windows;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _ingestRunning;

    private bool IngestRunning => _ingestRunning;

    private void OpenNewJob(string folder, string storePath)
    {
        new AppPreference().Write(new Preference
        {
            Key = AppPreference.LastJobKey,
            Value = folder
        });
        new AppStore().WriteLastStore(storePath);
        OpenJob.OpenFolder(this, folder);
    }

    private void StartJobIngest(string folder, string storePath, IReadOnlyList<string> pdfs)
    {
        if (_ingestRunning)
            return;

        _ingestRunning = true;
        ShowStatus("");
        var sources = pdfs.ToList();
        try
        {
            Task.Run(() => RunIngest(folder, storePath, sources));
        }
        catch (Exception)
        {
            _ingestRunning = false;
            ClearStatus();
        }
    }

    private void RunIngest(string folder, string storePath, List<string> pdfs)
    {
        var imported = false;
        try
        {
            Ingest.Import(folder, pdfs, ReportPage);
            imported = true;
            new AppPreference().Write(new Preference
            {
                Key = AppPreference.LastJobKey,
                Value = folder
            });
            new AppStore().WriteLastStore(storePath);
        }
        catch (Exception)
        {
            if (!imported)
                DeleteNewFolder(folder);
        }
        finally
        {
            EndIngest();
        }
    }

    private void ReportPage(string page)
    {
        try
        {
            Dispatcher.Invoke(() => ShowStatus(page));
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void ShowStatus(string page)
    {
        StatusPage.Text = page;
        StatusBusy.IsIndeterminate = true;
        StatusBusy.Visibility = Visibility.Visible;
    }

    private void ClearStatus()
    {
        StatusPage.Text = "";
        StatusBusy.IsIndeterminate = false;
        StatusBusy.Visibility = Visibility.Collapsed;
    }

    private void EndIngest()
    {
        try
        {
            Dispatcher.Invoke(() =>
            {
                _ingestRunning = false;
                ClearStatus();
                RefreshCommands();
            });
        }
        catch (InvalidOperationException)
        {
            _ingestRunning = false;
        }
    }

    internal static void DeleteNewFolder(string folder)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
            }

            if (!Directory.Exists(folder))
                return;

            GC.Collect();
            GC.WaitForPendingFinalizers();
            Thread.Sleep(100);
        }
    }
}
