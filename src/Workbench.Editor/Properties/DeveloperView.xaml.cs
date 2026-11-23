using System.Windows;
using System.Windows.Controls;

namespace Workbench.Editor;

public partial class DeveloperView : UserControl
{
    public DeveloperView()
    {
        InitializeComponent();
    }

    private void Shown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
            LoadLayerProperties(null);
    }
}
