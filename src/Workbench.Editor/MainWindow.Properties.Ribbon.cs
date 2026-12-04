using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private object? _propertiesReturnTab;

    private FormBuilderView? _formBuilderView;

    private DeveloperView? _developerView;

    private bool _propertiesHooked;

    private void PropertiesLoaded(object sender, RoutedEventArgs e)
    {
        if (_propertiesHooked)
            return;

        _propertiesHooked = true;
        _formBuilderView = new FormBuilderView { Visibility = Visibility.Collapsed };
        _developerView = new DeveloperView { Visibility = Visibility.Collapsed };
        EnsureFormLayout();
        EditorRibbon.SelectionChanged += PropertiesRibbonChanged;
        if (WorkbenchBody.Parent is Grid host)
        {
            host.Children.Add(_formBuilderView);
            host.Children.Add(_developerView);
        }
    }

    private void LinearToolClick(object sender, RoutedEventArgs e)
    {
        if (ToolIsArmed())
            return;

        ToolPick(sender, e);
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
        if (_formBuilderView is null || _developerView is null)
            return;

        var formBuilder = ReferenceEquals(EditorRibbon.SelectedItem, FormBuilderRibbonTab);
        var developer = ReferenceEquals(EditorRibbon.SelectedItem, DeveloperRibbonTab);
        _formBuilderView.Visibility = formBuilder ? Visibility.Visible : Visibility.Collapsed;
        _developerView.Visibility = developer ? Visibility.Visible : Visibility.Collapsed;
        if (!formBuilder && !developer)
            return;

        WorkbenchBody.Visibility = Visibility.Collapsed;
        TemplateTabs.Visibility = Visibility.Collapsed;
        if (developer)
            return;

        IReadOnlyList<PropertyKey> keys;
        try
        {
            keys = new AppCatalog().LoadScaffoldingProperties();
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            keys = Array.Empty<PropertyKey>();
        }

        _formBuilderView.Reload(keys);
    }

    private bool IsPropertyTab(object? item)
    {
        return ReferenceEquals(item, FormBuilderRibbonTab)
            || ReferenceEquals(item, DeveloperRibbonTab);
    }
}
