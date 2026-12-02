using System.IO;
using System.Windows;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void OpenNewJob(string folder, string storePath)
    {
        var message = Session.CreateAndOpen(this, folder);
        if (!string.IsNullOrEmpty(message))
        {
            MessageBox.Show(this, message, "New Job", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = AppPreference.LastJobKey,
                Value = folder
            });
            new AppStore().WriteLastStore(storePath);
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "New Job", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    internal static void FailNewJob(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            return;

        DeleteNewFolder(folder);
    }

    private static void DeleteNewFolder(string folder)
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
