using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Workbench.Data;

namespace Workbench.Editor;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private bool _developerModeReady;

    public MainWindow()
    {
        InitializeComponent();
        OpenJob.ReopenLast(this);
        RefreshCommands();
        ApplyDeveloperTab(new AppPreference().ReadDeveloperMode());
    }

    protected override void OnActivated(EventArgs e)
    {
        RefreshCommands();
        base.OnActivated(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        OpenJob.Release();
        base.OnClosed(e);
    }

    private void RefreshCommands()
    {
        AddPagesItem.IsEnabled = AddPages.JobReady();
        JobPropertiesItem.IsEnabled = OpenJob.IsOpen;
        MoveJobItem.IsEnabled = OpenJob.CanMove();
        DeletePageItem.IsEnabled = DeletePage.CanDelete() || OverlayChildSelected();
        RenamePagesItem.IsEnabled = OpenJob.IsOpen;
    }

    private void NewJobClick(object sender, RoutedEventArgs e)
    {
        var dialog = new NewJob
        {
            Owner = this
        };
        if (dialog.ShowDialog() != true)
            return;

        if (dialog.Pdfs.Count == 0)
            OpenNewJob(dialog.Folder, dialog.StorePath);
        else
        {
            var progress = new IngestProgress(dialog.Folder, dialog.Pdfs, true)
            {
                Owner = this
            };
            if (progress.ShowDialog() == true)
                OpenNewJob(dialog.Folder, dialog.StorePath);
        }

        RefreshCommands();
    }

    private void OpenJobClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenJob
        {
            Owner = this
        };
        dialog.ShowDialog();
        RefreshCommands();
    }

    private void MoveJobClick(object sender, RoutedEventArgs e)
    {
        if (!OpenJob.CanMove())
            return;

        var dialog = new MoveJob
        {
            Owner = this
        };
        dialog.ShowDialog();
        RefreshCommands();
    }

    private void JobPropertiesClick(object sender, RoutedEventArgs e)
    {
        if (!OpenJob.IsOpen)
            return;

        var dialog = new JobProperties
        {
            Owner = this
        };
        dialog.ShowDialog();
        RefreshCommands();
    }

    private void AddPagesClick(object sender, RoutedEventArgs e)
    {
        if (!AddPages.JobReady())
            return;

        var dialog = new AddPages
        {
            Owner = this
        };
        if (dialog.ShowDialog() != true)
            return;

        if (dialog.Pdfs.Count == 0)
            LoadPagePane();
        else
        {
            var progress = new IngestProgress(dialog.Folder, dialog.Pdfs, false)
            {
                Owner = this
            };
            if (progress.ShowDialog() == true)
                LoadPagePane();
        }

        RefreshCommands();
    }

    private void DeletePageClick(object sender, RoutedEventArgs e)
    {
        var overlayIds = new List<string>();
        var hosts = new List<string>();
        foreach (var pair in _overlayNodes)
        {
            if (!pair.Key.IsSelected || pair.Value.Id.Length == 0)
                continue;

            overlayIds.Add(pair.Value.Id);
            if (pair.Key.ParentId.Length > 0 && !hosts.Contains(pair.Key.ParentId))
                hosts.Add(pair.Key.ParentId);
        }

        var pages = MarkedPages();
        if (overlayIds.Count == 0 && pages.Count == 0)
        {
            if (!DeletePage.CanDelete())
                return;

            DeletePage.Run(this);
            RefreshCommands();
            return;
        }

        if (overlayIds.Count > 0 && !DeleteOverlayRows(overlayIds, hosts))
        {
            RefreshCommands();
            return;
        }

        if (pages.Count > 0)
            DeletePage.Run(this);

        RefreshCommands();
    }

    private void RenamePagesClick(object sender, RoutedEventArgs e)
    {
        if (!OpenJob.IsOpen)
            return;

        RenamePages.Run(this, Sheet);
        RefreshCommands();
    }

    private void DeveloperModeLoaded(object sender, RoutedEventArgs e)
    {
        if (_developerModeReady)
            return;

        var on = new AppPreference().ReadDeveloperMode();
        if (DeveloperModeItem.IsChecked != on)
            DeveloperModeItem.IsChecked = on;

        _developerModeReady = true;
        ApplyDeveloperTab(on);
    }

    private void DeveloperModeClick(object sender, RoutedEventArgs e)
    {
        if (!_developerModeReady)
            return;

        var on = DeveloperModeItem.IsChecked == true;
        new AppPreference().WriteDeveloperMode(on);
        ApplyDeveloperTab(on);
    }

    private void ApplyDeveloperTab(bool on)
    {
        DeveloperRibbonTab.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
    }
}
