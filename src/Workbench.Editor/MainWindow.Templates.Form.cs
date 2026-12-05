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

        if (!PropertiesDialog.Show(this, PropertiesTarget.DefaultItem(tool.Id)).Accepted)
            return;

        var item = CustomTemplateTab();
        if (item.Content is not SlotTreeView tree)
            return;

        ToolTemplate copy;
        try
        {
            var name = new AppCatalog().ReadItemName(tool.Id);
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
            Id = copy.Id,
            Tag = copy
        });
        TemplateTabs.SelectedItem = item;
        SaveCustomTemplateTabs();
        ReloadTemplateTabs(SelectedTemplateTabId());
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

        var selectedId = SelectedTemplateTabId();
        if (!PropertiesDialog.Show(this, PropertiesTarget.DefaultItem(tool.Id)).Accepted)
            return;

        ReloadTemplateTabs(selectedId);
    }

    private void EditCustomTool(SlotItem node)
    {
        if (node.Folder || node.Tag is not ToolTemplate tool || tool.IsDefault != 0 || string.IsNullOrEmpty(tool.Id))
            return;

        var selectedId = SelectedTemplateTabId();
        if (!PropertiesDialog.Show(this, PropertiesTarget.CustomItem(tool.Id)).Accepted)
            return;

        if (!ReloadTemplateTabs(selectedId))
            return;

        ReloadCustomTools();
    }

    private string SelectedTemplateTabId()
    {
        if (TemplateTabs.SelectedItem is TabItem selected && selected.Tag is TemplateTabMark mark)
            return mark.Id ?? "";

        return "";
    }

    private bool ReloadTemplateTabs(string selectedId)
    {
        if (!ApplyTemplateTabs())
            return false;

        if (selectedId.Length == 0)
            return true;

        foreach (TabItem item in TemplateTabs.Items)
        {
            if (item.Tag is not TemplateTabMark tab)
                continue;

            if (!string.Equals(tab.Id, selectedId, StringComparison.Ordinal))
                continue;

            TemplateTabs.SelectedItem = item;
            break;
        }

        return true;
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
