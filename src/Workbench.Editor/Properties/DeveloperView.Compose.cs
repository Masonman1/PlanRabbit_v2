using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public partial class DeveloperView
{
    private void ComposeDefaultsClick(object sender, RoutedEventArgs e)
    {
        if (!Catalog(() => new AppCatalog().ComposeDefaults()))
            Tell("The defaults could not be composed.");
    }
}
