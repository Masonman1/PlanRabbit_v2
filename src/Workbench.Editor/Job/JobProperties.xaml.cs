using System.Globalization;
using System.Windows;
using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class JobProperties : Window
{
    private readonly string _openFolder;

    public JobProperties(string openFolder)
    {
        _openFolder = openFolder ?? "";
        InitializeComponent();
        try
        {
            if (_openFolder.Length == 0)
                throw new InvalidOperationException("A job is not open.");

            using var held = JobSqlite.Open(_openFolder, SqliteOpenMode.ReadOnly);
            var header = new JobStore().ReadHeader(_openFolder, held);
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

        var openFolder = _openFolder;
        var holder = openFolder;
        string folder;
        var released = false;
        try
        {
            if (openFolder.Length == 0)
                throw new InvalidOperationException("A job is not open.");

            using var held = JobSqlite.Open(openFolder, SqliteOpenMode.ReadWrite);
            folder = new JobStore().SaveProperties(openFolder, held, number, name, DescriptionBox.Text ?? "", main._jobHandle, () =>
            {
                released = true;
                main._openFolder = "";
                main.ClearPagePane();
            });
            if (!JobStore.PathsEqual(folder, openFolder))
                holder = "";
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
            if (released)
            {
                main._openFolder = openFolder;
                try
                {
                    main.LoadPagePane();
                }
                catch (Exception openError)
                {
                    Refusal.Text = error.Message + " " + openError.Message;
                }
            }

            return;
        }

        var opened = false;
        try
        {
            new AppPreference().Write(new Preference
            {
                Key = AppPreference.LastJobKey,
                Value = folder
            });
            OpenJob.OpenFolder(main, folder, openFolder, full =>
            {
                main._openFolder = full;
                opened = true;
            });
            DialogResult = true;
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
            if (!opened && holder.Length == 0)
            {
                try
                {
                    OpenJob.OpenFolder(main, folder, openFolder, full => main._openFolder = full);
                }
                catch (Exception openError)
                {
                    Refusal.Text = error.Message + " " + openError.Message;
                }
            }
        }
    }
}
