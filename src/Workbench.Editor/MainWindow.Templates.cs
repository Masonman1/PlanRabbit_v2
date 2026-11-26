using System.Collections;
using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private string _templateRenameName = "";

    private TabItem? _templateRenameItem;

    private bool _templateTabsApplied;

    private bool _showDefaultsReady;

    private bool _templateAdvanced;

    internal bool TemplateAdvancedOpen => _templateAdvanced;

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

    private void TemplatesLinearClick(object sender, RoutedEventArgs e)
    {
        IReadOnlyList<PropertyKey> keys;
        Dictionary<string, string> values;
        var refusal = "";
        try
        {
            var catalog = new AppCatalog();
            keys = catalog.LoadScaffoldingProperties();
            values = PropertyValues(keys, catalog.LoadScaffoldBag());
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
            keys = Array.Empty<PropertyKey>();
            values = new Dictionary<string, string>(StringComparer.Ordinal);
            refusal = error.Message;
        }

        if (!FormOpener.Show(
                this,
                FormOpen.DefaultTool,
                FormOrder(keys),
                values,
                refusal,
                toolId: ToolTemplate.LinearDefaultId))
            return;

        var item = CustomTemplateTab();
        if (item.Content is not SlotTreeView tree)
            return;

        ToolTemplate copy;
        try
        {
            copy = new AppCatalog().CopyLinear(values);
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
        try
        {
            on = new AppPreference().ReadShowDefaultsTab();
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
        }

        if (ShowDefaultsTabItem.IsChecked != on)
            ShowDefaultsTabItem.IsChecked = on;
    }

    private void ShowDefaultsTabClick(object sender, RoutedEventArgs e)
    {
        var on = ShowDefaultsTabItem.IsChecked == true;
        try
        {
            new AppPreference().WriteShowDefaultsTab(on);
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
            ShowDefaultsTabItem.IsChecked = !on;
            return;
        }

        ApplyTemplateTabs();
    }

    private void ApplyTemplateTabs()
    {
        TemplateTabsState state;
        var showDefaults = false;
        try
        {
            state = new AppCatalog().ReadTemplateTabs();
            showDefaults = new AppPreference().ReadShowDefaultsTab();
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
            return;
        }

        TemplateTabs.Items.Clear();
        foreach (var tab in state.Tabs)
        {
            if (tab.IsDefaults && !showDefaults)
                continue;

            TemplateTabs.Items.Add(MakeTemplateTab(tab));
        }

        if (!HasCustomTemplateTab())
            AddTemplateTab();
    }

    private void TemplateTabMenuClick(object sender, MouseButtonEventArgs e)
    {
        var item = TemplateTabFrom(e.OriginalSource as DependencyObject);
        if (item is null || item.Header is TextBox)
            return;

        var source = e.OriginalSource as DependencyObject;
        var atMouse = e.ChangedButton == MouseButton.Right;
        if (atMouse && item.Content is SlotTreeView tree && tree.HitItem(source) is not null)
            return;

        e.Handled = true;
        if (!atMouse && OpenTemplateTool(item, source))
            return;

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (item.Header is TextBox)
                return;

            OfferTemplateTabMenu(item, atMouse);
        }), DispatcherPriority.Input);
    }

    private void TemplateTabKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.F2 || TemplateTabs.SelectedItem is not TabItem item || item.Header is TextBox)
            return;

        OfferTemplateTabMenu(item, atMouse: false);
        e.Handled = true;
    }

    private void OfferTemplateTabMenu(TabItem item, bool atMouse)
    {
        _templateRenameItem = null;
        item.IsSelected = true;
        var menu = new ContextMenu
        {
            PlacementTarget = item,
            Placement = atMouse ? PlacementMode.MousePoint : PlacementMode.Bottom
        };
        var add = new MenuItem { Header = "New tab" };
        add.Click += (_, _) => AddTemplateTab();
        menu.Items.Add(add);
        if (!IsDefaultsTab(item))
        {
            var rename = new MenuItem { Header = "Rename" };
            rename.Click += (_, _) => _templateRenameItem = item;
            var delete = new MenuItem { Header = "Delete" };
            delete.Click += (_, _) => DeleteTemplateTab(item);
            menu.Items.Add(rename);
            menu.Items.Add(delete);
        }

        menu.Closed += (_, _) =>
        {
            if (_templateRenameItem is null)
                return;

            var pending = _templateRenameItem;
            _templateRenameItem = null;
            BeginTemplateRename(pending);
        };
        menu.IsOpen = true;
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
        tree.RowReady += TemplateToolRowReady;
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

        try
        {
            new AppCatalog().SaveCustomTemplateTabs(tabs);
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
        }
    }

    private static void FillTemplateTree(SlotTreeView tree, IReadOnlyList<TemplateTabItemRecord> items)
    {
        var nodes = new Dictionary<string, SlotItem>(StringComparer.Ordinal);
        var rows = new List<TemplateTabItemRecord>();
        foreach (var item in items)
        {
            var id = item.ToolId.Length > 0 ? item.ToolId : item.FolderId;
            if (id.Length == 0 || nodes.ContainsKey(id))
                continue;

            if (item.ToolId.Length > 0 && item.Tool is null)
                continue;

            var node = new SlotItem { Id = id };
            if (item.ToolId.Length > 0)
            {
                node.Name = item.Tool!.Name;
                node.Tag = item.Tool;
            }
            else
            {
                node.Folder = true;
                node.Name = item.Name ?? "";
            }

            nodes.Add(id, node);
            rows.Add(item);
        }

        rows.Sort(CompareTemplateItem);
        foreach (var item in rows)
        {
            var id = item.ToolId.Length > 0 ? item.ToolId : item.FolderId;
            if (!nodes.TryGetValue(id, out var node))
                continue;

            if (item.ParentId.Length > 0 && nodes.TryGetValue(item.ParentId, out var parent))
            {
                node.Parent = parent;
                parent.Children.Add(node);
                continue;
            }

            if (item.ParentId.Length > 0)
                continue;

            tree.Items.Add(node);
        }
    }

    private static void CollectTemplateItems(IList nodes, string parentId, List<TemplateTabItemRecord> into)
    {
        var order = 0;
        foreach (var entry in nodes)
        {
            if (entry is not SlotItem node || node.IsPending || node.Id.Length == 0)
                continue;

            var row = new TemplateTabItemRecord
            {
                ParentId = parentId,
                SortOrder = order
            };
            if (node.Folder)
            {
                row.FolderId = node.Id;
                row.Name = node.Name ?? "";
            }
            else
            {
                row.ToolId = node.Id;
            }

            into.Add(row);
            order++;
            CollectTemplateItems(node.Children, node.Id, into);
        }
    }

    private static int CompareTemplateItem(TemplateTabItemRecord left, TemplateTabItemRecord right)
    {
        var parent = string.Compare(left.ParentId, right.ParentId, StringComparison.Ordinal);
        if (parent != 0)
            return parent;

        return left.SortOrder.CompareTo(right.SortOrder);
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

        if (tool.IsDefault != 0)
        {
            if (!IsDefaultsTab(tab))
                return false;

            EditDefaultTool(node);
            return true;
        }

        EditCustomTool(node);
        return true;
    }

    private void EditDefaultTool(SlotItem node)
    {
        if (node.Folder || node.Tag is not ToolTemplate tool || tool.IsDefault == 0 || string.IsNullOrEmpty(tool.Id))
            return;

        var values = ShowToolForm(tool, FormOpen.DefaultTool);
        if (values is null)
            return;

        try
        {
            new AppCatalog().SaveToolBag(tool, values);
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
            return;
        }

        node.Name = tool.Name ?? "";
    }

    private void TemplateToolRowReady(object? sender, SlotRowArgs e)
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

    private void TemplateTreeRightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not SlotTreeView tree)
            return;

        var source = e.OriginalSource as DependencyObject;
        var item = tree.HitItem(source);
        if (item is null)
            return;

        var tab = TemplateTabFrom(source);
        if (tab is null || !ReferenceEquals(tab.Content, tree))
            return;

        e.Handled = true;
        if (item.ContextMenu is not null)
            item.ContextMenu.IsOpen = true;
    }

    internal void DeleteTemplateSlot(SlotItem node)
    {
        if (node.Folder)
        {
            if (node.Children.Count > 0 || OnDefaultsTab(node) || FolderHasChildren(node.Id))
                return;

            ReleaseTemplateEdit(node);
            RemoveTemplateSlot(node);
            SaveCustomTemplateTabs();
            ReloadCustomTools();
            return;
        }

        if (node.Tag is not ToolTemplate tool || tool.IsDefault != 0 || string.IsNullOrEmpty(tool.Id))
            return;

        if (OnDefaultsTab(node))
            return;

        try
        {
            new AppCatalog().DeleteTool(tool.Id);
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
            return;
        }

        RemoveTemplateId(tool.Id, folder: false);
        SaveCustomTemplateTabs();
        ReloadCustomTools();
    }

    private void RemoveTemplateSlot(SlotItem node)
    {
        if (node.Id.Length > 0)
        {
            RemoveTemplateId(node.Id, node.Folder);
            return;
        }

        DetachTemplateSlot(node);
    }

    private void RemoveTemplateId(string id, bool folder)
    {
        foreach (TabItem item in TemplateTabs.Items)
        {
            if (IsDefaultsTab(item) || item.Content is not SlotTreeView tree)
                continue;

            DropTemplateId(tree.Items, id, folder);
        }

        DropTemplateId(CustomToolTree.Items, id, folder);
    }

    private static void DropTemplateId(IList nodes, string id, bool folder)
    {
        for (var i = nodes.Count - 1; i >= 0; i--)
        {
            if (nodes[i] is not SlotItem node)
                continue;

            if (node.Folder == folder && string.Equals(node.Id, id, StringComparison.Ordinal))
            {
                nodes.RemoveAt(i);
                node.Parent = null;
                continue;
            }

            if (node.Children.Count > 0)
                DropTemplateId(node.Children, id, folder);
        }
    }

    private void DetachTemplateSlot(SlotItem node)
    {
        if (node.Parent is SlotItem parent)
            parent.Children.Remove(node);
        else
        {
            foreach (TabItem item in TemplateTabs.Items)
            {
                if (item.Content is SlotTreeView tree)
                    tree.Items.Remove(node);
            }

            CustomToolTree.Items.Remove(node);
        }

        node.Parent = null;
    }

    private bool OnDefaultsTab(SlotItem node)
    {
        foreach (TabItem item in TemplateTabs.Items)
        {
            if (item.Content is not SlotTreeView tree)
                continue;

            if (!ContainsTemplateSlot(tree.Items, node))
                continue;

            return IsDefaultsTab(item);
        }

        return false;
    }

    private static bool ContainsTemplateSlot(IList nodes, SlotItem target)
    {
        foreach (var entry in nodes)
        {
            if (entry is not SlotItem node)
                continue;

            if (ReferenceEquals(node, target))
                return true;

            if (node.Children.Count > 0 && ContainsTemplateSlot(node.Children, target))
                return true;
        }

        return false;
    }

    private bool FolderHasChildren(string id)
    {
        if (id.Length == 0)
            return false;

        foreach (TabItem item in TemplateTabs.Items)
        {
            if (item.Content is SlotTreeView tree && TemplateFolderHasChildren(tree.Items, id))
                return true;
        }

        return TemplateFolderHasChildren(CustomToolTree.Items, id);
    }

    private static bool TemplateFolderHasChildren(IList nodes, string id)
    {
        foreach (var entry in nodes)
        {
            if (entry is not SlotItem node)
                continue;

            if (node.Folder && string.Equals(node.Id, id, StringComparison.Ordinal))
                return node.Children.Count > 0;

            if (node.Children.Count > 0 && TemplateFolderHasChildren(node.Children, id))
                return true;
        }

        return false;
    }

    private void ReleaseTemplateEdit(SlotItem node)
    {
        ReleaseTemplateEdit(CustomToolTree, node);
        foreach (TabItem item in TemplateTabs.Items)
        {
            if (item.Content is SlotTreeView tree)
                ReleaseTemplateEdit(tree, node);
        }
    }

    private static void ReleaseTemplateEdit(SlotTreeView tree, SlotItem node)
    {
        if (tree.Editing is not SlotItem editing)
            return;

        if (ReferenceEquals(editing, node)
            || (node.Id.Length > 0
                && editing.Folder
                && string.Equals(editing.Id, node.Id, StringComparison.Ordinal)))
            tree.ClearEdit();
    }

    private void EditCustomTool(SlotItem node)
    {
        if (node.Folder || node.Tag is not ToolTemplate tool || tool.IsDefault != 0 || string.IsNullOrEmpty(tool.Id))
            return;

        var values = ShowToolForm(tool, FormOpen.CustomTool);
        if (values is null)
            return;

        try
        {
            new AppCatalog().SaveCustomTool(tool, values);
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
            return;
        }

        RenameCustomToolRows(tool.Id, tool.Name ?? "");
    }

    private Dictionary<string, string>? ShowToolForm(ToolTemplate tool, FormOpen open)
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

        _templateAdvanced = true;
        bool accepted;
        try
        {
            accepted = FormOpener.Show(this, open, FormOrder(keys), values, refusal, toolId: tool.Id);
        }
        finally
        {
            _templateAdvanced = false;
        }

        if (!accepted)
            return null;

        return values;
    }

    private void RenameCustomToolRows(string id, string name)
    {
        foreach (TabItem item in TemplateTabs.Items)
        {
            if (item.Content is SlotTreeView tree)
                RenameCustomToolRows(tree.Items, id, name);
        }

        RenameCustomToolRows(CustomToolTree.Items, id, name);
    }

    private static void RenameCustomToolRows(IList nodes, string id, string name)
    {
        foreach (var entry in nodes)
        {
            if (entry is not SlotItem node)
                continue;

            if (!node.Folder
                && node.Tag is ToolTemplate tool
                && string.Equals(tool.Id, id, StringComparison.Ordinal))
            {
                tool.Name = name;
                node.Name = name;
            }

            if (node.Children.Count > 0)
                RenameCustomToolRows(node.Children, id, name);
        }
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

    private static bool IsDefaultsTab(TabItem item)
    {
        return item.Tag is TemplateTabMark mark && mark.IsDefaults;
    }

    private static bool TemplateCatalogFault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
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

    private static TabItem? TemplateTabFrom(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is TabItem item)
                return item;

            if (source is Visual || source is System.Windows.Media.Media3D.Visual3D)
                source = VisualTreeHelper.GetParent(source);
            else
                source = LogicalTreeHelper.GetParent(source);
        }

        return null;
    }

    private sealed class TemplateTabMark
    {
        public string Id { get; set; } = "";

        public bool IsDefaults { get; set; }

        public bool Exclude { get; set; }
    }
}
