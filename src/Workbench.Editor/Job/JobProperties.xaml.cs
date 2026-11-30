using System.Globalization;
using System.Windows;
using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class JobProperties : Window
{
    public JobProperties()
    {
        InitializeComponent();
        try
        {
            var folder = OpenJob.HeldFolder();
            if (folder.Length == 0)
                throw new InvalidOperationException("A job is not open.");

            using var held = JobSqlite.Open(folder, SqliteOpenMode.ReadOnly);
            var header = new JobStore().ReadHeader(folder, held);
            NumberBox.Text = header.Number.ToString(CultureInfo.InvariantCulture);
            NameBox.Text = header.Name;
            DescriptionBox.Text = header.Description;
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
            OkButton.IsEnabled = false;
        }
    }

    private void AcceptClick(object sender, RoutedEventArgs e)
    {
        if (Owner is not Window window)
        {
            Refusal.Text = "Job Properties needs its owner window.";
            return;
        }

        var name = NameBox.Text?.Trim() ?? "";
        if (name.Length == 0)
        {
            Refusal.Text = "A name is required.";
            return;
        }

        if (!long.TryParse(NumberBox.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
        {
            Refusal.Text = "A whole number is required.";
            return;
        }

        if (number <= 0)
        {
            Refusal.Text = "Number must be greater than zero.";
            return;
        }

        var openFolder = OpenJob.HeldFolder();
        string folder;
        try
        {
            folder = new JobStore().SaveProperties(number, name, DescriptionBox.Text ?? "");
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = AppPreference.LastJobKey,
                Value = folder
            });
            OpenJob.OpenFolder(window, folder, openFolder);
            DialogResult = true;
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
            if (!JobStore.IsJobOpen(JobStore.FolderOf(folder)))
            {
                try
                {
                    OpenJob.OpenFolder(window, folder, openFolder);
                }
                catch (Exception openError)
                {
                    Refusal.Text = error.Message + " " + openError.Message;
                }
            }
        }
    }
}
