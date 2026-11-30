using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _pageItemsArmed;

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        if (_pageItemsArmed)
            return;

        _pageItemsArmed = true;
        PageItems.PreviewMouseLeftButtonDown += OnSummaryChromeDown;
        PageItems.PreviewMouseLeftButtonUp += OnSummaryChromeUp;
        PageItems.MouseDoubleClick += OnSummaryOpen;
        PageItems.PreviewMouseRightButtonUp += OnSummaryProperties;
        Activated += (_, _) => ReloadInstanceLists();
        ReloadInstanceLists();
    }

    private void OnSummaryChromeDown(object sender, MouseButtonEventArgs e)
    {
        if (SummaryChrome(e.OriginalSource) is null)
            return;

        e.Handled = true;
    }

    private void OnSummaryChromeUp(object sender, MouseButtonEventArgs e)
    {
        var chrome = SummaryChrome(e.OriginalSource);
        if (chrome is not null)
        {
            e.Handled = true;
            if (e.ClickCount > 1)
                return;

            if (chrome is ToggleButton toggle)
                CommitSummaryVisible(toggle);
            else if (chrome is Button button && button.Tag is GeometryInstance instance)
                ShowInstanceColors(button, instance);

            return;
        }

        var row = ListRowFormat.InstanceOf(ListRowFormat.RowItem(e.OriginalSource));
        if (row is null)
            return;

        SelectInstanceChildren(row.Id);
    }

    private void OnSummaryOpen(object sender, MouseButtonEventArgs e)
    {
        if (SummaryChrome(e.OriginalSource) is not null)
            return;

        var instance = ListRowFormat.InstanceOf(ListRowFormat.RowItem(e.OriginalSource));
        if (instance is null)
            return;

        EditInstanceProperties(instance, FormOpen.SummaryInstance, null);
    }

    private void OnSummaryProperties(object sender, MouseButtonEventArgs e)
    {
        var item = ListRowFormat.RowItem(e.OriginalSource);
        var instance = ListRowFormat.InstanceOf(item);
        if (item is null || instance is null)
            return;

        item.IsSelected = true;
        var properties = new MenuItem { Header = "Properties" };
        properties.Click += (_, _) => EditInstanceProperties(instance, FormOpen.SummaryInstance, null);
        var delete = new MenuItem { Header = "Delete" };
        delete.Click += (_, _) => DeleteSummaryInstance(instance);
        var menu = new ContextMenu
        {
            PlacementTarget = PageItems,
            Placement = PlacementMode.MousePoint
        };
        menu.Items.Add(properties);
        menu.Items.Add(delete);
        menu.IsOpen = true;
        e.Handled = true;
    }

    private void DeleteSummaryInstance(GeometryInstance instance)
    {
        if (instance.Id.Length == 0)
            return;

        var folder = JobStore.FolderOf(OpenJob.HeldFolder());
        if (!JobStore.IsJobOpen(folder))
            return;

        try
        {
            var path = Path.Combine(folder, "project.sqlite");
            new GeometryStore(path).DeleteInstance(instance.Id);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return;
        }

        if (NextFinish is GeometryInstance armed
            && string.Equals(armed.Id, instance.Id, StringComparison.Ordinal))
            Sheet.ReleaseNextFinish();

        ApplyStoredInstances(null);
    }

    private static ButtonBase? SummaryChrome(object? source)
    {
        if (source is not DependencyObject current)
            return null;

        if (current is ButtonBase button)
            return button;

        return SlotTreeView.Ancestor<ButtonBase>(current);
    }

    private void ReloadInstanceLists()
    {
        var instances = LoadListedInstances();
        var rows = PageList(instances);
        var shown = ReadInstancePages();
        LoadInstanceToolNames();
        ListRowFormat.Fill(
            PageItems,
            rows,
            JobLength,
            instance => InstanceShown(instance, shown),
            InstanceToolName);
    }

    internal static double JobLength(GeometryInstance instance)
    {
        var sum = 0.0;
        foreach (var section in instance.Sections)
            sum += section.Length;

        return sum;
    }

    private static bool InstanceShown(GeometryInstance instance, Dictionary<string, bool>? shown)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var section in instance.Sections)
        {
            if (string.IsNullOrEmpty(section.PageId) || !seen.Add(section.PageId))
                continue;

            if (shown is not null && !PageShown(shown, instance.Id, section.PageId))
                return false;
        }

        return true;
    }

    private void CommitSummaryVisible(ToggleButton toggle)
    {
        if (toggle.Tag is not GeometryInstance instance || instance.Id.Length == 0)
            return;

        var visible = toggle.IsChecked != true;
        toggle.IsChecked = visible;
        try
        {
            SaveInstanceVisible(instance.Id, visible);
        }
        catch (Exception error)
        {
            toggle.IsChecked = !visible;
            MessageBox.Show(this, error.Message, "Instance", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ApplyStoredVisibility(instance.Id);
    }

    private IReadOnlyList<GeometryInstance> LoadListedInstances()
    {
        var folder = JobStore.FolderOf(OpenJob.HeldFolder());
        if (!JobStore.IsJobOpen(folder))
            return Array.Empty<GeometryInstance>();

        try
        {
            var path = Path.Combine(folder, "project.sqlite");
            return new GeometryStore(path).LoadJob();
        }
        catch (Exception error) when (error is IOException
            or ArgumentException
            or InvalidOperationException
            or DbException)
        {
            return Array.Empty<GeometryInstance>();
        }
    }
}
