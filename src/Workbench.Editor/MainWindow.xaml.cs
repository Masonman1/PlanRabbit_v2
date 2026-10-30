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

namespace Workbench.Editor;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        RefreshAddPages();
    }

    protected override void OnActivated(EventArgs e)
    {
        RefreshAddPages();
        base.OnActivated(e);
    }

    private void RefreshAddPages()
    {
        AddPagesItem.IsEnabled = AddPages.JobReady();
    }

    private void NewJobClick(object sender, RoutedEventArgs e)
    {
        if (NewJob.ImportRunning)
            return;

        var dialog = new NewJob
        {
            Owner = this
        };
        dialog.ShowDialog();
        RefreshAddPages();
    }

    private void AddPagesClick(object sender, RoutedEventArgs e)
    {
        if (!AddPages.JobReady())
            return;

        var dialog = new AddPages
        {
            Owner = this
        };
        dialog.ShowDialog();
    }
}
