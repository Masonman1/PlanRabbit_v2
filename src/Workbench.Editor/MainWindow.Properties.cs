using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private readonly List<string> _formOrder = new();

    private readonly HashSet<string> _formShown = new(StringComparer.Ordinal);

    private bool _formLaidOut;

    private object? _propertiesReturnTab;

    private AdvancedView? _advancedView;

    private FormBuilderView? _formBuilderView;

    private bool _propertiesHooked;

    private bool _formBagHeld;

    private FormBagKind _heldFormKind;

    private FormBag? _openFormBag;

    private FormDialog? _openForm;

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
        var back = _propertiesReturnTab;
        if (back is null || IsPropertyTab(back) || !EditorRibbon.Items.Contains(back))
            back = EditorRibbon.Items.Count > 0 ? EditorRibbon.Items[0] : null;

        if (back is not null)
            EditorRibbon.SelectedItem = back;

        AdvancedRibbonTab.Visibility = Visibility.Collapsed;
        FormBuilderRibbonTab.Visibility = Visibility.Collapsed;
        _propertiesReturnTab = null;
    }

    internal void RememberFormLayout(IReadOnlyList<string> order, IReadOnlyList<string> shown)
    {
        _formOrder.Clear();
        _formOrder.AddRange(order);
        _formShown.Clear();
        foreach (var key in shown)
        {
            if (!string.IsNullOrEmpty(key))
                _formShown.Add(key);
        }

        _formLaidOut = true;
        _openForm?.ApplySurface();
    }

    internal void AttachForm(FormDialog dialog)
    {
        _openForm = dialog;
    }

    internal void DetachForm(FormDialog dialog)
    {
        if (ReferenceEquals(_openForm, dialog))
            _openForm = null;
    }

    internal bool ShowsOnForm(string key)
    {
        if (string.IsNullOrEmpty(key))
            return false;

        if (!_formLaidOut)
            return IsScaffoldKey(key);

        return _formShown.Contains(key);
    }

    internal IReadOnlyList<PropertyKey> FormSurface(IReadOnlyList<PropertyKey> keys)
    {
        var shown = new List<PropertyKey>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (!_formLaidOut)
        {
            foreach (var key in keys)
            {
                if (key is null || string.IsNullOrEmpty(key.Key) || !IsScaffoldKey(key.Key) || !seen.Add(key.Key))
                    continue;

                shown.Add(key);
            }

            return shown;
        }

        var byKey = new Dictionary<string, PropertyKey>(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            if (key is null || string.IsNullOrEmpty(key.Key))
                continue;

            byKey[key.Key] = key;
        }

        foreach (var name in _formOrder)
        {
            if (!_formShown.Contains(name) || !byKey.TryGetValue(name, out var row) || !seen.Add(row.Key))
                continue;

            shown.Add(row);
        }

        return shown;
    }

    internal static bool IsScaffoldKey(string key)
    {
        return string.Equals(key, AppCatalog.ScaffoldName, StringComparison.Ordinal)
            || string.Equals(key, AppCatalog.ScaffoldColor, StringComparison.Ordinal)
            || string.Equals(key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal)
            || string.Equals(key, AppCatalog.ScaffoldIncludeOnProposal, StringComparison.Ordinal)
            || string.Equals(key, AppCatalog.ScaffoldIsAlternate, StringComparison.Ordinal);
    }

    private void RevealPropertyTabs()
    {
        if (!IsPropertyTab(EditorRibbon.SelectedItem))
            _propertiesReturnTab = EditorRibbon.SelectedItem;

        AdvancedRibbonTab.Visibility = Visibility.Visible;
        FormBuilderRibbonTab.Visibility = Visibility.Visible;
    }

    internal void HoldFormBag(FormBagKind kind)
    {
        _formBagHeld = true;
        _heldFormKind = kind;
    }

    internal bool TakeFormBag(out FormBagKind kind)
    {
        kind = _heldFormKind;
        var held = _formBagHeld;
        _formBagHeld = false;
        return held;
    }

    internal void ClearFormBag()
    {
        _formBagHeld = false;
    }

    internal void OpenAdvanced(FormBag bag)
    {
        _openFormBag = bag;
        if (!IsPropertyTab(EditorRibbon.SelectedItem))
            _propertiesReturnTab = EditorRibbon.SelectedItem;

        AdvancedRibbonTab.Visibility = Visibility.Visible;
        if (ReferenceEquals(EditorRibbon.SelectedItem, AdvancedRibbonTab))
            ShowPropertySurface();
        else
            EditorRibbon.SelectedItem = AdvancedRibbonTab;
    }

    internal void ShowFormBuilder()
    {
        FormBuilderRibbonTab.Visibility = Visibility.Visible;
        if (ReferenceEquals(EditorRibbon.SelectedItem, FormBuilderRibbonTab))
            ShowPropertySurface();
        else
            EditorRibbon.SelectedItem = FormBuilderRibbonTab;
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
        {
            _openFormBag = null;
            return;
        }

        WorkbenchBody.Visibility = Visibility.Collapsed;
        TemplateTabs.Visibility = Visibility.Collapsed;
        if (advanced && _openFormBag is not null)
        {
            _advancedView.Reload(_openFormBag.Keys, RowsFor(_openFormBag));
            return;
        }

        if (formBuilder && _openFormBag is not null)
        {
            _formBuilderView.Reload(_openFormBag.Keys);
            return;
        }

        IReadOnlyList<PropertyKey> keys;
        Dictionary<string, AppCatalog.ScaffoldBag> bag;
        try
        {
            var catalog = new AppCatalog();
            keys = catalog.LoadScaffoldingProperties();
            bag = catalog.LoadScaffoldBag();
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            keys = Array.Empty<PropertyKey>();
            bag = new Dictionary<string, AppCatalog.ScaffoldBag>(StringComparer.Ordinal);
        }

        if (advanced)
            _advancedView.Reload(keys, bag);
        else
            _formBuilderView.Reload(keys);
    }

    private static Dictionary<string, AppCatalog.ScaffoldBag> RowsFor(FormBag form)
    {
        var rows = new Dictionary<string, AppCatalog.ScaffoldBag>(StringComparer.Ordinal);
        if (form.Kind == FormBagKind.DefaultTool)
        {
            try
            {
                rows = new AppCatalog().LoadScaffoldBag();
            }
            catch (Exception error) when (error is InvalidOperationException
                or IOException
                or ArgumentException
                or DbException)
            {
                rows = new Dictionary<string, AppCatalog.ScaffoldBag>(StringComparer.Ordinal);
            }
        }

        foreach (var key in form.Keys)
        {
            if (!rows.TryGetValue(key.Key, out var row))
            {
                row = new AppCatalog.ScaffoldBag();
                rows[key.Key] = row;
            }

            if (form.Values.TryGetValue(key.Key, out var text))
                row.Value = text ?? "";
        }

        return rows;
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

    private static Dictionary<string, string> PropertyValues(
        IReadOnlyList<PropertyKey> keys,
        IReadOnlyDictionary<string, AppCatalog.ScaffoldBag> bag)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            if (bag.TryGetValue(key.Key, out var row))
                values[key.Key] = row.Value;
            else
                values[key.Key] = "";
        }

        return values;
    }

    private bool IsPropertyTab(object? item)
    {
        return ReferenceEquals(item, AdvancedRibbonTab)
            || ReferenceEquals(item, FormBuilderRibbonTab);
    }
}
