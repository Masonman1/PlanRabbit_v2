using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Ribbon;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private readonly Dictionary<string, string> _propertyTemporary = new(StringComparer.Ordinal);

    private readonly List<string> _formOrder = new();

    private object? _propertiesReturnTab;

    private AdvancedView? _advancedView;

    private FormBuilderView? _formBuilderView;

    private bool _propertiesHooked;

    private void PropertiesLoaded(object sender, RoutedEventArgs e)
    {
        if (_propertiesHooked)
            return;

        _propertiesHooked = true;
        _advancedView = new AdvancedView { Visibility = Visibility.Collapsed };
        _formBuilderView = new FormBuilderView { Visibility = Visibility.Collapsed };
        EditorRibbon.SelectionChanged += PropertiesRibbonChanged;
        if (WorkbenchBody.Parent is Grid host)
        {
            host.Children.Add(_advancedView);
            host.Children.Add(_formBuilderView);
        }
    }

    private void LinearToolClick(object sender, RoutedEventArgs e)
    {
        if (ToolIsArmed())
        {
            RevealPropertyTabs();
            ShowPropertyForm();
            return;
        }

        var before = NextFinish?.Id ?? "";
        ToolPick(sender, e);
        if (NextFinish is null || string.Equals(NextFinish.Id, before, StringComparison.Ordinal))
            return;

        RevealPropertyTabs();
        ShowPropertyForm();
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
        var back = _propertiesReturnTab;
        if (back is null || IsPropertyTab(back) || !EditorRibbon.Items.Contains(back))
            back = EditorRibbon.Items.Count > 0 ? EditorRibbon.Items[0] : null;

        if (back is not null)
            EditorRibbon.SelectedItem = back;

        AdvancedRibbonTab.Visibility = Visibility.Collapsed;
        FormBuilderRibbonTab.Visibility = Visibility.Collapsed;
        _propertiesReturnTab = null;
    }

    internal void RememberFormOrder(IReadOnlyList<string> keys)
    {
        _formOrder.Clear();
        _formOrder.AddRange(keys);
    }

    private void RevealPropertyTabs()
    {
        if (!IsPropertyTab(EditorRibbon.SelectedItem))
            _propertiesReturnTab = EditorRibbon.SelectedItem;

        AdvancedRibbonTab.Visibility = Visibility.Visible;
        FormBuilderRibbonTab.Visibility = Visibility.Visible;
    }

    private void ShowPropertyForm()
    {
        IReadOnlyList<PropertyKey> keys;
        var refusal = "";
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
            refusal = error.Message;
        }

        var values = PropertyValues(keys);
        if (!FormDialog.Show(this, FormOrder(keys), values, refusal))
            return;

        _propertyTemporary.Clear();
        foreach (var pair in values)
            _propertyTemporary[pair.Key] = pair.Value;

        ApplyArmed(values);
    }

    private void ShowPropertySurface()
    {
        if (_advancedView is null || _formBuilderView is null)
            return;

        var advanced = ReferenceEquals(EditorRibbon.SelectedItem, AdvancedRibbonTab);
        var formBuilder = ReferenceEquals(EditorRibbon.SelectedItem, FormBuilderRibbonTab);
        _advancedView.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
        _formBuilderView.Visibility = formBuilder ? Visibility.Visible : Visibility.Collapsed;
        if (!advanced && !formBuilder)
            return;

        WorkbenchBody.Visibility = Visibility.Collapsed;
        TemplateTabs.Visibility = Visibility.Collapsed;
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

        var values = PropertyValues(keys);
        if (advanced)
            _advancedView.Reload(keys, values);
        else
            _formBuilderView.Reload(keys);
    }

    private IReadOnlyList<PropertyKey> FormOrder(IReadOnlyList<PropertyKey> keys)
    {
        if (_formOrder.Count == 0)
            return keys;

        var byKey = new Dictionary<string, PropertyKey>(StringComparer.Ordinal);
        foreach (var key in keys)
            byKey[key.Key] = key;

        var ordered = new List<PropertyKey>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in _formOrder)
        {
            if (!byKey.TryGetValue(key, out var row) || !seen.Add(row.Key))
                continue;

            ordered.Add(row);
        }

        foreach (var key in keys)
        {
            if (seen.Add(key.Key))
                ordered.Add(key);
        }

        return ordered;
    }

    private Dictionary<string, string> PropertyValues(IReadOnlyList<PropertyKey> keys)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var key in keys)
            values[key.Key] = "";

        try
        {
            foreach (var pair in new AppCatalog().LoadBag(BagToolId()))
            {
                if (values.ContainsKey(pair.Key))
                    values[pair.Key] = pair.Value;
            }
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
        }

        if (NextFinish is GeometryInstance instance)
            CopyInstance(values, instance);

        foreach (var pair in _propertyTemporary)
        {
            if (values.ContainsKey(pair.Key))
                values[pair.Key] = pair.Value;
        }

        return values;
    }

    private static void CopyInstance(Dictionary<string, string> values, GeometryInstance instance)
    {
        if (values.ContainsKey(AppCatalog.ScaffoldName) && instance.Name.Length > 0)
            values[AppCatalog.ScaffoldName] = instance.Name;

        if (values.ContainsKey(AppCatalog.ScaffoldColor) && instance.Color.Length > 0)
            values[AppCatalog.ScaffoldColor] = instance.Color;

        foreach (var pair in instance.Bag.Values)
        {
            if (values.ContainsKey(pair.Key) && pair.Value.Length > 0)
                values[pair.Key] = pair.Value;
        }
    }

    private void ApplyArmed(IReadOnlyDictionary<string, string> values)
    {
        if (NextFinish is not GeometryInstance instance)
            return;

        if (values.TryGetValue(AppCatalog.ScaffoldName, out var name))
            instance.Name = name;

        if (values.TryGetValue(AppCatalog.ScaffoldColor, out var color))
            instance.Color = color;

        foreach (var pair in values)
            instance.Bag.Values[pair.Key] = pair.Value;
    }

    private string BagToolId()
    {
        var id = NextFinish?.ToolId ?? "";
        if (id.Length == 0 || string.Equals(id, LinearToolId, StringComparison.Ordinal))
            return ToolTemplate.LinearDefaultId;

        return id;
    }

    private bool IsPropertyTab(object? item)
    {
        return ReferenceEquals(item, AdvancedRibbonTab)
            || ReferenceEquals(item, FormBuilderRibbonTab);
    }
}
