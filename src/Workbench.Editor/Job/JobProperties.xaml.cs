using System.Globalization;
using System.Windows;
using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class JobProperties : Window
{
    private readonly string _openFolder;

    public JobProperties(JobSession session, string openFolder)
    {
        _openFolder = openFolder ?? "";
        InitializeComponent();
        if (session is null || session.Phase != JobSession.State.Open)
        {
            Refusal.Text = "A job is not open.";
            OkButton.IsEnabled = false;
            return;
        }

        if (!JobStore.TryCanonical(_openFolder, out var folder))
        {
            Refusal.Text = "Path does not exist.";
            OkButton.IsEnabled = false;
            return;
        }

        if (!JobStore.IsComplete(folder))
        {
            Refusal.Text = "Incomplete job folder is refused.";
            OkButton.IsEnabled = false;
            return;
        }

        try
        {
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
        if (Owner is not MainWindow main)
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

        var message = main.Session.SaveProperties(main, number, name, DescriptionBox.Text ?? "");
        if (message is not null)
        {
            Refusal.Text = message;
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = AppPreference.LastJobKey,
                Value = main.Session.Folder
            });
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
            return;
        }

        DialogResult = true;
    }
}
