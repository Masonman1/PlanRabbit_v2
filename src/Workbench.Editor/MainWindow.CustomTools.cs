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
        while (true)
        {
            try
            {
                tabs.Clear();
                foreach (var tab in new AppCatalog().ReadTemplateTabs().Tabs)
                {
                    if (tab.IsDefaults || tab.Exclude)
                        continue;

                    tabs.Add(tab);
                }

                break;
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                break;
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                break;
            }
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
        while (true)
        {
            try
            {
                return (new AppPreference().Read(CustomToolTabKey)?.Value ?? "").Trim();
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(null, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return "";
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                return "";
            }
        }
    }

    private static void WriteCustomToolTab(string id)
    {
        while (true)
        {
            try
            {
                new AppPreference().Write(new Preference
                {
                    Key = CustomToolTabKey,
                    Value = id
                });
                return;
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(null, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                return;
            }
        }
    }

    private void CustomToolRowReady(object? sender, SlotRowArgs e)
    {
        if (e.Row.DataContext is not SlotItem node
            || node.Folder
            || node.Tag is not ToolTemplate tool
            || string.IsNullOrEmpty(tool.Id))
        {
            ToolRow.Apply(e.Row, null, null);
            return;
        }

        ToolRow.Apply(e.Row, () => StartCustomTool(tool), () => OpenToolEditor(node));
    }

    private void CustomToolRightClick(object sender, MouseButtonEventArgs e)
    {
        var item = CustomToolTree.HitItem(e.OriginalSource as DependencyObject);
        if (item?.ContextMenu is null)
            return;

        SlotTreeView.OpenRowMenu(item.ContextMenu);
        e.Handled = true;
    }

    private void CustomToolOpen(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        var node = TemplateToolRow(e.OriginalSource as DependencyObject);
        if (node is null || node.Folder || node.Tag is not ToolTemplate tool || string.IsNullOrEmpty(tool.Id))
            return;

        OpenToolEditor(node);
        e.Handled = true;
    }

    private void StartCustomTool(ToolTemplate tool)
    {
        if (string.IsNullOrEmpty(tool.Id))
            return;

        if (!PageHasScale())
            return;

        var opened = PropertiesDialog.Show(this, PropertiesTarget.NewInstance(tool.Id, Session.Folder));
        if (!opened.Accepted || opened.InstanceId.Length == 0)
            return;

        Sheet.Arm(opened.InstanceId, PageIdOfSheet(Sheet));
    }
}
