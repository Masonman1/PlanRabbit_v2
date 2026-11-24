using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private const string CustomToolTabKey = "custom-tool-tab";

    private bool _customToolHooked;

    private bool _customToolFilling;

    private void CustomToolTreeLoaded(object sender, RoutedEventArgs e)
    {
        if (!_customToolHooked)
        {
            _customToolHooked = true;
            EditorRibbon.SelectionChanged += CustomToolRibbonChanged;
            CustomToolTree.PreviewMouseRightButtonUp += CustomToolRightClick;
            CustomToolTree.MouseDoubleClick += CustomToolOpen;
        }

        ReloadCustomTools();
    }

    private void CustomToolRibbonChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, EditorRibbon))
            return;

        if (ReferenceEquals(EditorRibbon.SelectedItem, TemplatesRibbonTab))
            return;

        ReloadCustomTools();
    }

    private void CustomToolTabChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_customToolFilling)
            return;

        if (CustomToolTabs.SelectedItem is not TemplateTabRecord tab || string.IsNullOrEmpty(tab.Id))
        {
            ApplyCustomToolTree(null);
            return;
        }

        WriteCustomToolTab(tab.Id);
        ApplyCustomToolTree(tab);
    }

    private void ReloadCustomTools()
    {
        var tabs = new List<TemplateTabRecord>();
        try
        {
            foreach (var tab in new AppCatalog().ReadTemplateTabs().Tabs)
            {
                if (tab.IsDefaults || tab.Exclude)
                    continue;

                tabs.Add(tab);
            }
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
        }

        var prefer = "";
        if (CustomToolTabs.SelectedItem is TemplateTabRecord selected && !string.IsNullOrEmpty(selected.Id))
            prefer = selected.Id;
        else
            prefer = ReadCustomToolTabId();

        TemplateTabRecord? match = null;
        foreach (var tab in tabs)
        {
            if (string.Equals(tab.Id, prefer, StringComparison.Ordinal))
            {
                match = tab;
                break;
            }
        }

        if (match is null && tabs.Count > 0)
            match = tabs[0];

        _customToolFilling = true;
        try
        {
            CustomToolTabs.ItemsSource = tabs;
            CustomToolTabs.SelectedItem = match;
        }
        finally
        {
            _customToolFilling = false;
        }

        ApplyCustomToolTree(match);
    }

    private void ApplyCustomToolTree(TemplateTabRecord? tab)
    {
        CustomToolTree.Items.Clear();
        if (tab is null)
            return;

        FillTemplateTree(CustomToolTree, tab.Items);
    }

    private static string ReadCustomToolTabId()
    {
        try
        {
            return (new AppPreference().Read(CustomToolTabKey).Value ?? "").Trim();
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
            return "";
        }
    }

    private static void WriteCustomToolTab(string id)
    {
        try
        {
            new AppPreference().Write(new Preference
            {
                Key = CustomToolTabKey,
                Value = id
            });
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
        }
    }

    private void CustomToolRowReady(object sender, SlotRowArgs e)
    {
        if (e.Row.DataContext is not SlotItem node
            || node.Folder
            || node.Tag is not ToolTemplate tool
            || string.IsNullOrEmpty(tool.Id))
        {
            ToolRow.Apply(e.Row, null, null);
            return;
        }

        Action? properties = tool.IsDefault == 0
            ? () => EditCustomTool(node)
            : () => EditDefaultTool(node);
        ToolRow.Apply(e.Row, () => StartCustomTool(tool), properties);
    }

    private void CustomToolRightClick(object sender, MouseButtonEventArgs e)
    {
        var item = CustomToolTree.HitItem(e.OriginalSource as DependencyObject);
        if (item?.ContextMenu is null)
            return;

        item.ContextMenu.IsOpen = true;
        e.Handled = true;
    }

    private void CustomToolOpen(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        var node = TemplateToolRow(e.OriginalSource as DependencyObject);
        if (node is null || node.Folder || node.Tag is not ToolTemplate tool || string.IsNullOrEmpty(tool.Id))
            return;

        if (tool.IsDefault != 0)
            EditDefaultTool(node);
        else
            EditCustomTool(node);

        e.Handled = true;
    }

    private void StartCustomTool(ToolTemplate tool)
    {
        if (string.IsNullOrEmpty(tool.Id))
            return;

        if (!PageHasScale())
            return;

        var instance = CreateToolInstance(tool, FormBagKind.NewInstance);
        if (instance is null)
            return;

        Sheet.Arm(instance);
    }

    private GeometryInstance? CreateToolInstance(ToolTemplate tool, FormBagKind kind)
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return null;

        IReadOnlyList<PropertyKey> keys;
        Dictionary<string, string> values;
        var refusal = "";
        try
        {
            var catalog = new AppCatalog();
            keys = catalog.LoadScaffoldingProperties();
            values = catalog.ReadFormText(tool.Id);
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
            keys = Array.Empty<PropertyKey>();
            values = new Dictionary<string, string>(StringComparer.Ordinal);
            refusal = error.Message;
        }

        var toolName = tool.Name ?? "";
        if (toolName.Trim().Length > 0)
            values[AppCatalog.ScaffoldName] = toolName;

        var open = FormOpen.NewInstance;
        if (kind == FormBagKind.DefaultTool)
            open = FormOpen.DefaultTool;
        else if (kind == FormBagKind.CustomTool)
            open = FormOpen.CustomTool;

        if (!FormOpener.Show(this, open, FormOrder(keys), values, refusal, toolId: tool.Id))
            return null;

        values.TryGetValue(AppCatalog.ScaffoldName, out var entered);
        var typed = (entered ?? "").Trim();
        var instanceName = typed.Length == 0 ? toolName : typed;
        var instance = new GeometryInstance
        {
            Id = Guid.NewGuid().ToString("D"),
            ToolId = LinearToolList.IsDefault(tool) || string.IsNullOrEmpty(tool.Id)
                ? LinearToolId
                : tool.Id,
            Name = instanceName,
            Type = AppCatalog.CanonicalType(tool.Kind)
        };
        if (values.TryGetValue(AppCatalog.ScaffoldColor, out var color))
            instance.Color = color ?? "";

        foreach (var pair in values)
            instance.Bag.Values[pair.Key] = pair.Value ?? "";

        instance.Bag.Values.Remove(AppCatalog.ScaffoldTakeoff);

        try
        {
            var path = Path.Combine(JobStore.OpenFolder, "project.sqlite");
            new GeometryStore(path).WriteInstance(instance);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return null;
        }

        return instance;
    }
}
