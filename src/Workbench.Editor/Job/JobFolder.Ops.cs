using System.IO;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void OpenNewJob(string folder, string storePath)
    {
        var openFolder = OpenJob.HeldFolder();
        new AppPreference().Write(new Preference
        {
            Key = AppPreference.LastJobKey,
            Value = folder
        });
        new AppStore().WriteLastStore(storePath);
        OpenJob.OpenFolder(this, folder, openFolder);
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
