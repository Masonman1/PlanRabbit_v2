using System.Windows;
using System.Windows.Controls;

namespace Workbench.Editor;

public partial class MainWindow
{
    private object? _propertiesReturnTab;

    private DeveloperView? _developerView;

    private bool _propertiesHooked;

    private void PropertiesLoaded(object sender, RoutedEventArgs e)
    {
        if (_propertiesHooked)
            return;

        _propertiesHooked = true;
        _developerView = new DeveloperView { Visibility = Visibility.Collapsed };
        EditorRibbon.SelectionChanged += PropertiesRibbonChanged;
        if (WorkbenchBody.Parent is Grid host)
            host.Children.Add(_developerView);
    }

    private void LinearToolClick(object sender, RoutedEventArgs e)
    {
        var tool = LinearToolList.StoredDefault();
        if (tool is null)
            return;

        ShowToolForm(tool, FormOpen.DefaultTool);
    }

    private void PropertiesRibbonChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, EditorRibbon))
            return;

        if (IsPropertyTab(EditorRibbon.SelectedItem)
            && e.RemovedItems.Count == 1
            && !IsPropertyTab(e.RemovedItems[0]))
            _propertiesReturnTab = e.RemovedItems[0];

        ShowPropertySurface();
    }

    private void PropertiesReturnClick(object sender, RoutedEventArgs e)
    {
        LeaveProperties();
    }

    private void LeaveProperties()
    {
        var back = _propertiesReturnTab;
        if (back is null || IsPropertyTab(back) || !EditorRibbon.Items.Contains(back))
            back = EditorRibbon.Items.Count > 0 ? EditorRibbon.Items[0] : null;

        if (back is not null)
            EditorRibbon.SelectedItem = back;

        _propertiesReturnTab = null;
    }

    private void ShowPropertySurface()
    {
        if (_developerView is null)
            return;

        var developer = ReferenceEquals(EditorRibbon.SelectedItem, DeveloperRibbonTab);
        _developerView.Visibility = developer ? Visibility.Visible : Visibility.Collapsed;
        if (!developer)
            return;

        WorkbenchBody.Visibility = Visibility.Collapsed;
        TemplateTabs.Visibility = Visibility.Collapsed;
    }

    private bool IsPropertyTab(object? item)
    {
        return ReferenceEquals(item, DeveloperRibbonTab);
    }
}
