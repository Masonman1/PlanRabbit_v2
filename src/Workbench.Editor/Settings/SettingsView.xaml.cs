using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SettingsView : UserControl
{
    private bool _widthReady;

    public SettingsView()
    {
        InitializeComponent();
        Loaded += WidthLoaded;
    }

    private void WidthLoaded(object sender, RoutedEventArgs e)
    {
        if (_widthReady)
            return;

        LineWidthSlider.Value = new AppPreference().ReadLineWidth();
        _widthReady = true;
        LineWidthSlider.ValueChanged += LineWidthChanged;
    }

    private void LineWidthChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_widthReady)
            return;

        new AppPreference().WriteLineWidth(e.NewValue);
        RepaintSheets();
    }

    private static void RepaintSheets()
    {
        if (Application.Current is null)
            return;

        foreach (Window window in Application.Current.Windows)
            RepaintSheets(window);
    }

    private static void RepaintSheets(DependencyObject node)
    {
        if (node is SheetView sheet)
        {
            sheet.RepaintSections();
            return;
        }

        var count = VisualTreeHelper.GetChildrenCount(node);
        for (var i = 0; i < count; i++)
            RepaintSheets(VisualTreeHelper.GetChild(node, i));
    }
}
