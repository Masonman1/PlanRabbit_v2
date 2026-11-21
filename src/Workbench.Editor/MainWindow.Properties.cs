using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private const string FormLayoutKey = "form-layout";

    private readonly List<string> _formOrder = new();

    private readonly HashSet<string> _formShown = new(StringComparer.Ordinal);

    private readonly Dictionary<string, double> _formWidths = new(StringComparer.Ordinal);

    private readonly Dictionary<string, double> _formHeights = new(StringComparer.Ordinal);

    private string _formLayoutSaved = "";

    private bool _formLayoutReady;

    private bool _formLaidOut;

    private object? _propertiesReturnTab;

    private AdvancedView? _advancedView;

    private AdvancedTree? _advancedTree;

    private FormBuilderView? _formBuilderView;

    private DeveloperView? _developerView;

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
        _advancedTree = new AdvancedTree { Visibility = Visibility.Collapsed };
        _formBuilderView = new FormBuilderView { Visibility = Visibility.Collapsed };
        _developerView = new DeveloperView { Visibility = Visibility.Collapsed };
        EnsureFormLayout();
        EditorRibbon.SelectionChanged += PropertiesRibbonChanged;
        if (WorkbenchBody.Parent is Grid host)
        {
            host.Children.Add(_advancedView);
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

    internal void EnsureFormLayout()
    {
        if (_formLayoutReady)
            return;

        string stored;
        try
        {
            stored = new AppPreference().Read(FormLayoutKey).Value ?? "";
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            _formLayoutReady = true;
            return;
        }
        catch (Exception error) when (LayoutFault(error))
        {
            return;
        }

        _formLayoutReady = true;
        if (!TryReadFormLayout(stored))
            return;

        _formLaidOut = true;
        _formLayoutSaved = FormatFormLayout();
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
        SaveFormLayout();
        _openForm?.ApplySurface();
    }

    internal void HoldFormWidth(string key, double width)
    {
        if (string.IsNullOrEmpty(key))
            return;

        _formWidths[key] = FormFields.Snap(width);
    }

    internal void HoldFormHeight(string key, double height)
    {
        if (string.IsNullOrEmpty(key))
            return;

        _formHeights[key] = FormFields.Snap(height);
    }

    internal IReadOnlyList<string> FormLayoutOrder()
    {
        return _formOrder;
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
        DeveloperRibbonTab.Visibility = Visibility.Visible;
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
        DeveloperRibbonTab.Visibility = Visibility.Visible;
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
        if (_advancedView is null || _advancedTree is null || _formBuilderView is null || _developerView is null)
            return;

        var advanced = ReferenceEquals(EditorRibbon.SelectedItem, AdvancedRibbonTab);
        var formBuilder = ReferenceEquals(EditorRibbon.SelectedItem, FormBuilderRibbonTab);
        var developer = ReferenceEquals(EditorRibbon.SelectedItem, DeveloperRibbonTab);
        _advancedView.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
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

        if (advanced && _openFormBag is not null)
        {
            var rows = RowsFor(_openFormBag);
            _advancedView.Reload(_openFormBag.Keys, rows);
            _advancedTree.Reload(_openFormBag.Keys, rows);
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
        {
            _advancedView.Reload(keys, bag);
            _advancedTree.Reload(keys, bag);
        }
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
            || ReferenceEquals(item, FormBuilderRibbonTab)
            || ReferenceEquals(item, DeveloperRibbonTab);
    }

    private void SaveFormLayout()
    {
        var text = FormatFormLayout();
        if (string.Equals(text, _formLayoutSaved, StringComparison.Ordinal))
            return;

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = FormLayoutKey,
                Value = text
            });
            _formLayoutSaved = text;
        }
        catch (Exception error) when (LayoutFault(error))
        {
        }
    }

    private string FormatFormLayout()
    {
        var lines = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in _formOrder)
        {
            if (string.IsNullOrEmpty(key) || !seen.Add(key))
                continue;

            var width = _formWidths.TryGetValue(key, out var storedWidth)
                ? storedWidth.ToString(CultureInfo.InvariantCulture)
                : "";
            var height = _formHeights.TryGetValue(key, out var storedHeight)
                ? storedHeight.ToString(CultureInfo.InvariantCulture)
                : "";
            lines.Add(string.Join("|", EscapeLayout(key), _formShown.Contains(key) ? "1" : "0", width, height));
        }

        return string.Join("\n", lines);
    }

    private bool TryReadFormLayout(string stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
            return false;

        var order = new List<string>();
        var shown = new HashSet<string>(StringComparer.Ordinal);
        var widths = new Dictionary<string, double>(StringComparer.Ordinal);
        var heights = new Dictionary<string, double>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in stored.Split('\n'))
        {
            var text = line.EndsWith('\r') ? line[..^1] : line;
            if (text.Length == 0)
                continue;

            if (!TryReadLayoutLine(text, out var key, out var onForm, out var width, out var height))
                return false;

            if (!seen.Add(key))
                return false;

            order.Add(key);
            if (onForm)
                shown.Add(key);

            if (width is not null)
                widths[key] = FormFields.Snap(width.Value);

            if (height is not null)
                heights[key] = FormFields.Snap(height.Value);
        }

        if (order.Count == 0)
            return false;

        _formOrder.Clear();
        _formOrder.AddRange(order);
        _formShown.Clear();
        foreach (var key in shown)
            _formShown.Add(key);

        _formWidths.Clear();
        _formHeights.Clear();
        foreach (var pair in widths)
        {
            _formWidths[pair.Key] = pair.Value;
            FormFields.SetWidth(pair.Key, pair.Value);
        }

        foreach (var pair in heights)
        {
            _formHeights[pair.Key] = pair.Value;
            FormFields.SetHeight(pair.Key, pair.Value);
        }

        return true;
    }

    private static bool TryReadLayoutLine(
        string text,
        out string key,
        out bool onForm,
        out double? width,
        out double? height)
    {
        key = "";
        onForm = false;
        width = null;
        height = null;
        var fields = SplitLayout(text);
        if (fields.Count != 4 || fields[0].Length == 0)
            return false;

        if (fields[1] != "0" && fields[1] != "1")
            return false;

        if (!TryLayoutSize(fields[2], out width) || !TryLayoutSize(fields[3], out height))
            return false;

        key = fields[0];
        onForm = fields[1] == "1";
        return true;
    }

    private static bool TryLayoutSize(string text, out double? size)
    {
        size = null;
        if (text.Length == 0)
            return true;

        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            || !double.IsFinite(value))
            return false;

        size = value;
        return true;
    }

    private static List<string> SplitLayout(string text)
    {
        var fields = new List<string>();
        var built = new StringBuilder();
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (character == '\\' && index + 1 < text.Length)
            {
                index++;
                var escaped = text[index];
                if (escaped == 'n')
                    built.Append('\n');
                else if (escaped == 'r')
                    built.Append('\r');
                else
                    built.Append(escaped);

                continue;
            }

            if (character == '|')
            {
                fields.Add(built.ToString());
                built.Clear();
                continue;
            }

            built.Append(character);
        }

        fields.Add(built.ToString());
        return fields;
    }

    private static string EscapeLayout(string text)
    {
        return text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("|", "\\|", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }

    private static bool LayoutFault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
    }
}
