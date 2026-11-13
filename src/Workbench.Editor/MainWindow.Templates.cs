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
        var item = TemplateTabs.SelectedItem as TabItem;
        if (item is null)
            item = AddTemplateTab();

        if (item.Content is not SlotTreeView tree)
            return;

        ToolTemplate copy;
        try
        {
            copy = new AppCatalog().CopyDefaultLinear();
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return;
        }

        tree.Items.Add(new SlotItem
        {
            Name = copy.Name,
            Id = copy.Id,
            Tag = copy
        });
    }

    private void TemplateTabsLoaded(object sender, RoutedEventArgs e)
    {
        if (TemplateTabs.Items.Count == 0)
            AddTemplateTab();
    }

    private void TemplateTabMenuClick(object sender, MouseButtonEventArgs e)
    {
        var item = TemplateTabFrom(e.OriginalSource as DependencyObject);
        if (item is null || item.Header is TextBox)
            return;

        var atMouse = e.ChangedButton == MouseButton.Right;
        e.Handled = true;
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
        var rename = new MenuItem { Header = "Rename" };
        rename.Click += (_, _) => _templateRenameItem = item;
        menu.Items.Add(add);
        menu.Items.Add(rename);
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
        var item = new TabItem
        {
            Header = TemplateTitle("Templates"),
            Content = new SlotTreeView()
        };
        TemplateTabs.Items.Add(item);
        TemplateTabs.SelectedItem = item;
        return item;
    }

    private void BeginTemplateRename(TabItem item)
    {
        if (item.Header is TextBox)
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

        var name = cancel ? _templateRenameName : (box.Text ?? "").Trim();
        if (name.Length == 0)
            name = _templateRenameName;

        item.Header = TemplateTitle(name);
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
}
