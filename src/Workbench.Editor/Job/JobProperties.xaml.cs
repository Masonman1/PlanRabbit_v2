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

        while (true)
        {
            try
            {
                using var held = JobSqlite.Open(folder, SqliteOpenMode.ReadOnly);
                var header = new JobStore().ReadHeader(folder, held);
                NumberBox.Text = header.Number.ToString(CultureInfo.InvariantCulture);
                NameBox.Text = header.Name;
                DescriptionBox.Text = header.Description;
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                OkButton.IsEnabled = false;
                break;
            }
            catch (Exception error)
            {
                Refusal.Text = error.Message;
                OkButton.IsEnabled = false;
                break;
            }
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
        if (ExternalFault.WasShown(message))
            return;

        if (message is not null)
        {
            Refusal.Text = message;
            return;
        }

        while (true)
        {
            try
            {
                new AppPreference().Write(new Preference
                {
                    Key = AppPreference.LastJobKey,
                    Value = main.Session.Folder
                });
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error)
            {
                Refusal.Text = error.Message;
                return;
            }
        }

        DialogResult = true;
    }
}
