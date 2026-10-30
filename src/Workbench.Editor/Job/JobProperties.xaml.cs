using System.Globalization;
using System.Windows;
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
            var header = new JobStore().ReadHeader();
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
            OpenJob.OpenFolder(window, folder);
            DialogResult = true;
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
            if (!JobStore.IsOpen)
            {
                try
                {
                    OpenJob.OpenFolder(window, folder);
                }
                catch (Exception openError)
                {
                    Refusal.Text = error.Message + " " + openError.Message;
                }
            }
        }
    }
}
