using System.IO;
using System.Windows;
using Microsoft.Data.Sqlite;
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
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SqliteException)
        {
            MessageBox.Show(
                this,
                "The job was created. The last-job write failed. " + error.Message,
                "New Job",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        string? storeMessage;
        try
        {
            storeMessage = new AppStore().WriteLastStore(storePath);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SqliteException)
        {
            MessageBox.Show(
                this,
                "The job was created. The last-store write failed. " + error.Message,
                "New Job",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        if (storeMessage is not null)
        {
            MessageBox.Show(
                this,
                "The job was created. The last-store write failed. " + storeMessage,
                "New Job",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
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
        if (!JobStore.TryCanonical(folder, out var canonical) || !Directory.Exists(canonical))
            return;

        Directory.Delete(canonical, recursive: true);
    }
}
