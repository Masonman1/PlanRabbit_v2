using System.Collections;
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
    private TabItem? _templateRenameItem;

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

        ToolRow.Apply(e.Row, () => StartCustomTool(tool), () => OpenToolEditor(node));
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
            SlotTreeView.OpenRowMenu(item.ContextMenu);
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
}
