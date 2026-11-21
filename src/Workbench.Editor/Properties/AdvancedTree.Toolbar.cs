using System.Windows;

namespace Workbench.Editor;

public partial class AdvancedTree
{
    private void FormBuilderClick(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow window)
            window.ShowFormBuilder();
    }
}
