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
    internal readonly JobSession Session = new();

    internal string _openFolder => Session.Folder;

    public MainWindow()
    {
        InitializeComponent();
        EditorRibbon.SelectionChanged += PlaygroundRibbonChanged;
        var message = Session.ReopenLast(this);
        if (!string.IsNullOrEmpty(message))
            MessageBox.Show(this, message, "Open Job", MessageBoxButton.OK, MessageBoxImage.Warning);

        RefreshCommands();
    }

    private void PlaygroundRibbonChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, EditorRibbon))
            return;

        var playground = ReferenceEquals(EditorRibbon.SelectedItem, PlaygroundRibbonTab);
        PlaygroundHost.Visibility = playground ? Visibility.Visible : Visibility.Collapsed;
        if (playground)
            WorkbenchBody.Visibility = Visibility.Collapsed;
    }

    protected override void OnActivated(EventArgs e)
    {
        RefreshCommands();
        base.OnActivated(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        var message = Session.Close(this);
        if (!string.IsNullOrEmpty(message))
            MessageBox.Show(message, "Open Job", MessageBoxButton.OK, MessageBoxImage.Warning);

        base.OnClosed(e);
    }

    private void RefreshCommands()
    {
        var open = Session.Phase == JobSession.State.Open;
        AddPagesItem.IsEnabled = AddPages.JobReady(Session);
        JobPropertiesItem.IsEnabled = open;
        MoveJobItem.IsEnabled = open && OpenJob.CanMove();
        DeletePageItem.IsEnabled = DeletePage.CanDelete(_openFolder) || OverlayChildSelected();
        RenamePagesItem.IsEnabled = open;
    }

    private void NewJobClick(object sender, RoutedEventArgs e)
    {
        NewJob dialog;
        try
        {
            dialog = new NewJob
            {
                Owner = this
            };
            if (dialog.ShowDialog() != true)
                return;
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "New Job", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (dialog.Pdfs.Count == 0)
            OpenNewJob(dialog.Folder, dialog.StorePath);
        else
        {
            IngestProgress progress;
            try
            {
                progress = new IngestProgress(dialog.Folder, dialog.Pdfs)
                {
                    Owner = this
                };
                progress.ShowDialog();
            }
            catch (Exception)
            {
                FailNewJob(dialog.Folder);
                throw;
            }

            if (progress.Outcome.Value == IngestOutcome.Kind.Success)
                OpenNewJob(dialog.Folder, dialog.StorePath);
            else
            {
                FailNewJob(dialog.Folder);
                if (progress.Outcome.Value == IngestOutcome.Kind.Failure)
                    MessageBox.Show(this, progress.Outcome.Message, "New Job", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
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
        var folder = _openFolder;
        if (Session.Phase != JobSession.State.Open || !OpenJob.CanMove())
            return;

        var dialog = new MoveJob(folder)
        {
            Owner = this
        };
        dialog.ShowDialog();
        RefreshCommands();
    }

    private void JobPropertiesClick(object sender, RoutedEventArgs e)
    {
        var folder = _openFolder;
        if (Session.Phase != JobSession.State.Open)
            return;

        var dialog = new JobProperties(Session, folder)
        {
            Owner = this
        };
        dialog.ShowDialog();
        RefreshCommands();
    }

    private void AddPagesClick(object sender, RoutedEventArgs e)
    {
        if (!AddPages.JobReady(Session))
            return;

        var dialog = new AddPages(Session)
        {
            Owner = this
        };
        if (dialog.ShowDialog() != true)
            return;

        if (dialog.Pdfs.Count == 0)
            Session.ShowPage(this);
        else
        {
            var progress = new IngestProgress(dialog.Folder, dialog.Pdfs)
            {
                Owner = this
            };
            progress.ShowDialog();
            if (progress.Outcome.Value == IngestOutcome.Kind.Success)
                Session.ShowPage(this);
            else if (progress.Outcome.Value == IngestOutcome.Kind.Failure)
                MessageBox.Show(this, progress.Outcome.Message, "Add Pages", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            if (!DeletePage.CanDelete(_openFolder))
                return;

            DeletePage.Run(this, _openFolder);
            RefreshCommands();
            return;
        }

        if (overlayIds.Count > 0 && !DeleteOverlayRows(overlayIds, hosts))
        {
            RefreshCommands();
            return;
        }

        if (pages.Count > 0)
            DeletePage.Run(this, _openFolder);

        RefreshCommands();
    }

    private void RenamePagesClick(object sender, RoutedEventArgs e)
    {
        if (Session.Phase != JobSession.State.Open)
            return;

        RenamePages.Run(this, Sheet, _openFolder);
        RefreshCommands();
    }
}
