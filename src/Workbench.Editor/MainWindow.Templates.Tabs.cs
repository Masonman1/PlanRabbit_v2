using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private string _templateRenameName = "";

    private bool _templateTabsApplied;

    private bool _showDefaultsReady;

    private void TemplatesRibbonChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, EditorRibbon))
            return;

        ApplyTemplateWorkspace();
    }

    private void ApplyTemplateWorkspace()
    {
        if (TemplateTabs is null || WorkbenchBody is null || EditorRibbon is null)
            return;

        var templates = ReferenceEquals(EditorRibbon.SelectedItem, TemplatesRibbonTab);
        WorkbenchBody.Visibility = templates ? Visibility.Collapsed : Visibility.Visible;
        TemplateTabs.Visibility = templates ? Visibility.Visible : Visibility.Collapsed;
    }

    private void TemplateFolderClick(object sender, RoutedEventArgs e)
    {
        ActiveCustomTemplateTree()?.BeginFolder(null);
    }

    private void TemplateSubfolderClick(object sender, RoutedEventArgs e)
    {
        var tree = ActiveCustomTemplateTree();
        if (tree is null)
            return;

        SlotNode? parent = null;
        if (tree.SelectedItem is SlotItem selected
            && selected.Folder
            && !selected.IsPending
            && selected.Id.Length > 0)
        {
            parent = selected;
        }

        tree.BeginFolder(parent);
    }

    private SlotTreeView? ActiveCustomTemplateTree()
    {
        if (TemplateTabs.SelectedItem is not TabItem item || IsDefaultsTab(item))
            return null;

        return item.Content as SlotTreeView;
    }

    private void TemplateFolderCommit(object? sender, SlotFolderCommit e)
    {
        if (e.Node is not SlotItem node || !node.Folder)
        {
            e.Cancel = true;
            return;
        }

        Dispatcher.BeginInvoke(new Action(SaveCustomTemplateTabs));
    }

    private void TemplateTabsLoaded(object sender, RoutedEventArgs e)
    {
        if (_templateTabsApplied)
            return;

        _templateTabsApplied = true;
        ApplyTemplateTabs();
    }

    private void ShowDefaultsTabLoaded(object sender, RoutedEventArgs e)
    {
        if (_showDefaultsReady || ShowDefaultsTabItem is null)
            return;

        _showDefaultsReady = true;
        var on = false;
        while (true)
        {
            try
            {
                on = new AppPreference().ReadShowDefaultsTab();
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

        if (ShowDefaultsTabItem.IsChecked != on)
            ShowDefaultsTabItem.IsChecked = on;
    }

    private void ShowDefaultsTabClick(object sender, RoutedEventArgs e)
    {
        var on = ShowDefaultsTabItem.IsChecked == true;
        if (!File.Exists(AppCatalog.DefaultPath()))
        {
            ShowDefaultsTabItem.IsChecked = !on;
            return;
        }

        new AppPreference().WriteShowDefaultsTab(on);

        ApplyTemplateTabs();
    }

    private bool ApplyTemplateTabs()
    {
        if (!File.Exists(AppCatalog.DefaultPath()))
            return false;

        var state = new AppCatalog().ReadTemplateTabs();
        var showDefaults = new AppPreference().ReadShowDefaultsTab();

        TemplateTabs.Items.Clear();
        foreach (var tab in state.Tabs)
        {
            if (tab.IsDefaults && !showDefaults)
                continue;

            TemplateTabs.Items.Add(MakeTemplateTab(tab));
        }

        if (!HasCustomTemplateTab())
            AddTemplateTab();

        return true;
    }

    private TabItem AddTemplateTab()
    {
        var item = MakeTemplateTab(new TemplateTabRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = "Templates"
        });
        TemplateTabs.Items.Add(item);
        TemplateTabs.SelectedItem = item;
        SaveCustomTemplateTabs();
        return item;
    }

    private void DeleteTemplateTab(TabItem item)
    {
        if (IsDefaultsTab(item))
            return;

        TemplateTabs.Items.Remove(item);
        SaveCustomTemplateTabs();
    }

    private void BeginTemplateRename(TabItem item)
    {
        if (IsDefaultsTab(item) || item.Header is TextBox)
            return;

        _templateRenameName = TemplateHeaderText(item);
        var box = new TextBox
        {
            Text = _templateRenameName,
            MinWidth = 40,
            Tag = item,
            VerticalAlignment = VerticalAlignment.Center
        };
        box.KeyDown += TemplateRenameKey;
        box.LostKeyboardFocus += TemplateRenameBlur;
        item.Header = box;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!ReferenceEquals(item.Header, box))
                return;

            box.Focus();
            box.SelectAll();
        }), DispatcherPriority.ApplicationIdle);
    }

    private void TemplateRenameKey(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box)
            return;

        if (e.Key != Key.Enter && e.Key != Key.Escape)
            return;

        e.Handled = true;
        FinishTemplateRename(box, e.Key == Key.Escape);
    }

    private void TemplateRenameBlur(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox box)
            FinishTemplateRename(box, cancel: false);
    }

    private void FinishTemplateRename(TextBox box, bool cancel)
    {
        if (box.Tag is not TabItem item || !ReferenceEquals(item.Header, box))
            return;

        if (IsDefaultsTab(item))
        {
            item.Header = TemplateTitle(AppCatalog.DefaultsTabName);
            return;
        }

        var name = cancel ? _templateRenameName : (box.Text ?? "").Trim();
        if (name.Length == 0)
            name = _templateRenameName;

        item.Header = TemplateTitle(name);
        SaveCustomTemplateTabs();
    }

    private TabItem CustomTemplateTab()
    {
        if (TemplateTabs.SelectedItem is TabItem selected && !IsDefaultsTab(selected))
            return selected;

        foreach (TabItem item in TemplateTabs.Items)
        {
            if (!IsDefaultsTab(item))
                return item;
        }

        return AddTemplateTab();
    }

    private bool HasCustomTemplateTab()
    {
        foreach (TabItem item in TemplateTabs.Items)
        {
            if (!IsDefaultsTab(item))
                return true;
        }

        return false;
    }

    private TabItem MakeTemplateTab(TemplateTabRecord tab)
    {
        var defaults = tab.IsDefaults;
        var tree = new SlotTreeView();
        tree.RowReady += CustomToolRowReady;
        FillTemplateTree(tree, tab.Items);
        tree.PreviewMouseRightButtonUp += TemplateTreeRightClick;
        if (!defaults)
        {
            tree.Moved += TemplateItemsMoved;
            tree.FolderCommit += TemplateFolderCommit;
        }

        return new TabItem
        {
            Header = TemplateTitle(defaults ? AppCatalog.DefaultsTabName : tab.Name),
            Tag = new TemplateTabMark
            {
                Id = tab.Id,
                IsDefaults = defaults,
                Exclude = tab.Exclude
            },
            Content = tree
        };
    }

    private void TemplateItemsMoved(object? sender, SlotMoveArgs e)
    {
        SaveCustomTemplateTabs();
    }

    private void SaveCustomTemplateTabs()
    {
        var tabs = new List<TemplateTabRecord>();
        var order = 1;
        foreach (TabItem item in TemplateTabs.Items)
        {
            if (item.Tag is not TemplateTabMark mark || mark.IsDefaults)
                continue;

            var record = new TemplateTabRecord
            {
                Id = mark.Id,
                Name = TemplateHeaderText(item),
                SortOrder = order,
                Exclude = mark.Exclude
            };
            if (item.Content is SlotTreeView tree)
                CollectTemplateItems(tree.Items, "", record.Items);

            tabs.Add(record);
            order++;
        }

        while (true)
        {
            try
            {
                new AppCatalog().SaveCustomTemplateTabs(tabs);
                return;
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                return;
            }
        }
    }

    private static bool IsDefaultsTab(TabItem item)
    {
        return item.Tag is TemplateTabMark mark && mark.IsDefaults;
    }

    private static string TemplateHeaderText(TabItem item)
    {
        if (item.Header is TextBlock block)
            return block.Text ?? "";

        return item.Header as string ?? "";
    }

    private static TextBlock TemplateTitle(string name)
    {
        return new TextBlock
        {
            Text = name,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    private sealed class TemplateTabMark
    {
        public string Id { get; set; } = "";

        public bool IsDefaults { get; set; }

        public bool Exclude { get; set; }
    }
}
