using System.Windows;
using System.Windows.Controls;

namespace Workbench.Editor;

public partial class DeveloperView : UserControl
{
    public DeveloperView()
    {
        InitializeComponent();
        AttachLayerGrid();
    }

    private void Shown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
            LoadLayers();
    }

    private void LoadLayers()
    {
        LayerList.ItemsSource = Array.Empty<string>();
        LoadLayerProperties(null);
    }
}
