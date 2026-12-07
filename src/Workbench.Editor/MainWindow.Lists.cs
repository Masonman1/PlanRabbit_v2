using System.Windows;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void ListsClick(object sender, RoutedEventArgs e)
    {
        var dialog = new ListManager
        {
            Owner = this
        };
        dialog.ShowDialog();
    }
}
