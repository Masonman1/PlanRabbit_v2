using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void TemplatesLinearClick(object sender, RoutedEventArgs e)
    {
        ToolTemplate? tool = null;
        foreach (var row in LinearToolList.Load())
        {
            if (!string.Equals(row.Id, ToolTemplate.LinearDefaultId, StringComparison.Ordinal))
                continue;

            tool = row;
            break;
        }

        if (tool is null)
            return;

        tool.Name = "";
        if (!ShowToolForm(tool, FormOpen.DefaultTool))
            return;

        var item = CustomTemplateTab();
        if (item.Content is not SlotTreeView tree)
            return;

        ToolTemplate copy;
        try
        {
            var name = new AppCatalog().ReadToolName(tool.Id);
            copy = new AppCatalog().CopyLinear(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [AppCatalog.ScaffoldName] = name
            });
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
            return;
        }

        tree.Items.Add(new SlotItem
        {
            Name = copy.Name,
            Id = copy.Id,
            Tag = copy
        });
        TemplateTabs.SelectedItem = item;
        SaveCustomTemplateTabs();
    }

    private bool OpenTemplateTool(TabItem tab, DependencyObject? source)
    {
        if (TemplateTabs.Visibility != Visibility.Visible)
            return false;

        if (!ReferenceEquals(TemplateTabs.SelectedItem, tab))
            return false;

        var node = TemplateToolRow(source);
        if (node is null || node.Folder || node.Tag is not ToolTemplate tool || string.IsNullOrEmpty(tool.Id))
            return false;

        if (tool.IsDefault != 0 && !IsDefaultsTab(tab))
            return false;

        OpenToolEditor(node);
        return true;
    }

    private void OpenToolEditor(SlotItem node)
    {
        if (node.Tag is not ToolTemplate tool)
            return;

        if (tool.IsDefault != 0)
            EditDefaultTool(node);
        else
            EditCustomTool(node);
    }

    private void EditDefaultTool(SlotItem node)
    {
        if (node.Folder || node.Tag is not ToolTemplate tool || tool.IsDefault == 0 || string.IsNullOrEmpty(tool.Id))
            return;

        if (!ShowToolForm(tool, FormOpen.DefaultTool))
            return;

        try
        {
            var name = new AppCatalog().ReadToolName(tool.Id);
            tool.Name = name;
            node.Name = name;
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
        }
    }

    private void EditCustomTool(SlotItem node)
    {
        if (node.Folder || node.Tag is not ToolTemplate tool || tool.IsDefault != 0 || string.IsNullOrEmpty(tool.Id))
            return;

        if (!ShowToolForm(tool, FormOpen.CustomTool))
            return;

        var selectedId = "";
        if (TemplateTabs.SelectedItem is TabItem selected && selected.Tag is TemplateTabMark mark)
            selectedId = mark.Id ?? "";

        if (!ApplyTemplateTabs())
            return;

        if (selectedId.Length > 0)
        {
            foreach (TabItem item in TemplateTabs.Items)
            {
                if (item.Tag is not TemplateTabMark tab)
                    continue;

                if (!string.Equals(tab.Id, selectedId, StringComparison.Ordinal))
                    continue;

                TemplateTabs.SelectedItem = item;
                break;
            }
        }

        ReloadCustomTools();
    }

    private bool ShowToolForm(ToolTemplate tool, FormOpen open)
    {
        IReadOnlyList<PropertyKey> keys;
        Dictionary<string, string> values;
        var refusal = "";
        try
        {
            var catalog = new AppCatalog();
            keys = catalog.LoadScaffoldingProperties();
            var text = catalog.ReadFormText(tool.Id);
            values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var key in keys)
                values[key.Key] = text.TryGetValue(key.Key, out var value) ? value ?? "" : "";

            var toolName = (tool.Name ?? "").Trim();
            if (toolName.Length > 0)
                values[AppCatalog.ScaffoldName] = toolName;
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
            keys = Array.Empty<PropertyKey>();
            values = new Dictionary<string, string>(StringComparer.Ordinal);
            refusal = error.Message;
        }

        return FormOpener.Show(this, open, keys, values, refusal, toolId: tool.Id);
    }

    private static SlotItem? TemplateToolRow(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is FrameworkElement element && element.DataContext is SlotItem item)
                return item;

            if (source is Visual || source is System.Windows.Media.Media3D.Visual3D)
                source = VisualTreeHelper.GetParent(source);
            else
                source = LogicalTreeHelper.GetParent(source);
        }

        return null;
    }
}
