using System.Configuration;
using System.Data;
using System.Windows;

namespace Workbench.Editor;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        if (RasterWorker.IsRaster(e.Args))
        {
            Environment.Exit(RasterWorker.Run(e.Args));
        }

        base.OnStartup(e);
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }
}

