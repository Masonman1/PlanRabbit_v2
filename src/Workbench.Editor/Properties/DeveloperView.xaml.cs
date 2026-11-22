using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Workbench.Data;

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
        LayerList.ItemsSource = ReadLayers();
    }

    private static IReadOnlyList<string> ReadLayers()
    {
        try
        {
            return new AppCatalog().ReadPropertyLayers();
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return Array.Empty<string>();
        }
    }

    private void UpdateBagsClick(object sender, RoutedEventArgs e)
    {
        if (!Catalog(() =>
            {
                new AppCatalog().UpdateBags();
                return true;
            }))
            Tell("The bags could not be updated.");
    }
}
