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

    private AdvancedTree? _advancedTree;

    private FormBuilderView? _formBuilderView;

    private DeveloperView? _developerView;

    private bool _propertiesHooked;

    private FormBag? _openFormBag;

    private void PropertiesLoaded(object sender, RoutedEventArgs e)
    {
        if (_propertiesHooked)
            return;

        _propertiesHooked = true;
        _advancedTree = new AdvancedTree { Visibility = Visibility.Collapsed };
        _formBuilderView = new FormBuilderView { Visibility = Visibility.Collapsed };
        _developerView = new DeveloperView { Visibility = Visibility.Collapsed };
        EnsureFormLayout();
        EditorRibbon.SelectionChanged += PropertiesRibbonChanged;
        if (WorkbenchBody.Parent is Grid host)
        {
            host.Children.Add(_advancedTree);
            host.Children.Add(_formBuilderView);
            host.Children.Add(_developerView);
        }
    }

    private void LinearToolClick(object sender, RoutedEventArgs e)
    {
        if (ToolIsArmed())
        {
            RevealPropertyTabs();
            return;
        }

        var before = NextFinish?.Id ?? "";
        ToolPick(sender, e);
        if (NextFinish is null || string.Equals(NextFinish.Id, before, StringComparison.Ordinal))
            return;

        RevealPropertyTabs();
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
        if (ReferenceEquals(EditorRibbon.SelectedItem, FormBuilderRibbonTab))
        {
            ReturnFromFormBuilder();
            return;
        }

        LeaveProperties();
    }

    private void ReturnFromFormBuilder()
    {
        var form = _openForm;
        form?.ApplySurface();
        if (AdvancedRibbonTab.Visibility == Visibility.Visible && EditorRibbon.Items.Contains(AdvancedRibbonTab))
        {
            EditorRibbon.SelectedItem = AdvancedRibbonTab;
            FormBuilderRibbonTab.Visibility = Visibility.Collapsed;
        }
        else
        {
            LeaveProperties();
        }

        if (form is null)
            return;

        form.Dispatcher.BeginInvoke(new Action(form.ReturnForward));
    }

    private void LeaveProperties()
    {
        var back = _propertiesReturnTab;
        if (back is null || IsPropertyTab(back) || !EditorRibbon.Items.Contains(back))
            back = EditorRibbon.Items.Count > 0 ? EditorRibbon.Items[0] : null;

        if (back is not null)
            EditorRibbon.SelectedItem = back;

        AdvancedRibbonTab.Visibility = Visibility.Collapsed;
        FormBuilderRibbonTab.Visibility = Visibility.Collapsed;
        DeveloperRibbonTab.Visibility = Visibility.Collapsed;
        _propertiesReturnTab = null;
    }

    private void RevealPropertyTabs()
    {
        if (!IsPropertyTab(EditorRibbon.SelectedItem))
            _propertiesReturnTab = EditorRibbon.SelectedItem;

        AdvancedRibbonTab.Visibility = Visibility.Visible;
        FormBuilderRibbonTab.Visibility = Visibility.Visible;
        DeveloperRibbonTab.Visibility = Visibility.Visible;
    }

    internal void OpenAdvanced(FormBag bag)
    {
        _openFormBag = bag;
        if (!IsPropertyTab(EditorRibbon.SelectedItem))
            _propertiesReturnTab = EditorRibbon.SelectedItem;

        AdvancedRibbonTab.Visibility = Visibility.Visible;
        DeveloperRibbonTab.Visibility = Visibility.Visible;
        if (ReferenceEquals(EditorRibbon.SelectedItem, AdvancedRibbonTab))
            ShowPropertySurface();
        else
            EditorRibbon.SelectedItem = AdvancedRibbonTab;
    }

    internal void LoadAdvanced()
    {
        _advancedTree?.Load();
    }

    private void ShowPropertySurface()
    {
        if (_advancedTree is null || _formBuilderView is null || _developerView is null)
            return;

        var advanced = ReferenceEquals(EditorRibbon.SelectedItem, AdvancedRibbonTab);
        var formBuilder = ReferenceEquals(EditorRibbon.SelectedItem, FormBuilderRibbonTab);
        var developer = ReferenceEquals(EditorRibbon.SelectedItem, DeveloperRibbonTab);
        _advancedTree.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
        _formBuilderView.Visibility = formBuilder ? Visibility.Visible : Visibility.Collapsed;
        _developerView.Visibility = developer ? Visibility.Visible : Visibility.Collapsed;
        if (!advanced && !formBuilder && !developer)
        {
            _openFormBag = null;
            return;
        }

        WorkbenchBody.Visibility = Visibility.Collapsed;
        TemplateTabs.Visibility = Visibility.Collapsed;
        if (developer)
            return;

        if (advanced)
        {
            _advancedTree.Load();
            return;
        }

        if (formBuilder && _openFormBag is not null)
        {
            _formBuilderView.Reload(_openFormBag.Keys);
            return;
        }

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
        return ReferenceEquals(item, AdvancedRibbonTab)
            || ReferenceEquals(item, FormBuilderRibbonTab)
            || ReferenceEquals(item, DeveloperRibbonTab);
    }
}
