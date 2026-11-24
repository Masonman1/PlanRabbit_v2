using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public partial class DeveloperView
{
    private void ImportLayerPropertiesClick(object sender, RoutedEventArgs e)
    {
        if (!OpenForEdit())
            return;

        if (!Catalog(() => new AppCatalog().ImportPropertyRows()))
        {
            Tell("The properties could not be imported.");
            return;
        }

        LoadLayerProperties(null);
    }
}
