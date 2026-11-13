using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void PaintInstanceFaces()
    {
        foreach (var pair in _instanceNodes)
        {
            if (pair.Value.Instance is null)
                continue;

            ApplyInstanceFace(pair.Key, pair.Value);
        }
    }

    private void ApplyInstanceFace(PageTreeNode node, InstanceNodeInfo info)
    {
        if (info.Instance is not GeometryInstance instance)
            return;

        var name = InstanceFaceName(instance, InstanceToolName(instance));
        if (!string.Equals(node.Name, name, StringComparison.Ordinal))
            node.Name = name;

        var sections = new List<GeometrySection>();
        foreach (var section in instance.Sections)
        {
            if (string.Equals(section.PageId, info.PageId, StringComparison.Ordinal))
                sections.Add(section);
        }

        var text = ListRowFormat.FormatLength(PageListLength(instance, sections));
        if (info.Total is not null && !string.Equals(info.Total.Text, text, StringComparison.Ordinal))
            info.Total.Text = text;

        PaintInstanceCluster(info, instance);
        ApplyInstanceMark(info);
    }

    internal static string InstanceFaceName(GeometryInstance instance, string toolName)
    {
        if (instance.Name.Length > 0)
            return instance.Name;

        return toolName;
    }

    private static void PaintInstanceCluster(InstanceNodeInfo info, GeometryInstance instance)
    {
        var color = instance.Color ?? "";
        if (info.Swatch is not null && !string.Equals(info.ShownColor, color, StringComparison.Ordinal))
        {
            info.Swatch.Background = ListRowFormat.Swatch(color);
            info.ShownColor = color;
        }

        if (info.VisibleToggle is not null && info.VisibleToggle.IsChecked != info.Visible)
            info.VisibleToggle.IsChecked = info.Visible;
    }

    private void InstanceColorClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not PageTreeNode node)
            return;

        if (!_instanceNodes.TryGetValue(node, out var info) || info.Instance is not GeometryInstance instance)
            return;

        ShowInstanceColors(button, instance);
        e.Handled = true;
    }

    private void ShowInstanceColors(FrameworkElement target, GeometryInstance instance)
    {
        if (instance.Id.Length == 0)
            return;

        var menu = new ContextMenu
        {
            PlacementTarget = target,
            Placement = PlacementMode.Bottom
        };
        foreach (var choice in OverlayColors)
        {
            var item = new MenuItem
            {
                Header = choice.Name,
                Tag = choice.Hex
            };
            item.Click += (_, _) => ApplyInstanceColor(instance, choice.Hex);
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    private void ApplyInstanceColor(GeometryInstance instance, string color)
    {
        if (instance.Id.Length == 0)
            return;

        var stored = color.ToUpperInvariant();
        var previous = instance.Color;
        instance.Color = stored;
        try
        {
            SaveInstanceFace(instance);
        }
        catch (Exception error)
        {
            instance.Color = previous;
            MessageBox.Show(this, error.Message, "Instance", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ShareInstanceFace(instance);
        PaintInstanceFaces();
        RepaintInstanceSections();
        PaintSummaryColor(instance);
    }

    private void InstanceVisibleClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton toggle || toggle.Tag is not PageTreeNode node)
            return;

        if (!_instanceNodes.TryGetValue(node, out var info) || info.Instance is not GeometryInstance instance)
            return;

        if (instance.Id.Length == 0)
            return;

        var visible = toggle.IsChecked == true;
        var previous = info.Visible;
        info.Visible = visible;
        try
        {
            SaveInstancePage(instance.Id, info.PageId, visible);
        }
        catch (Exception error)
        {
            info.Visible = previous;
            toggle.IsChecked = previous;
            MessageBox.Show(this, error.Message, "Instance", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ApplyStoredVisibility(instance.Id);
        e.Handled = true;
    }

    private Dictionary<string, bool>? ReadInstancePages()
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return null;

        try
        {
            var path = System.IO.Path.Combine(JobStore.OpenFolder, "project.sqlite");
            var shown = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var row in new GeometryStore(path).ReadPageVisible())
            {
                if (row.InstanceId.Length == 0 || row.PageId.Length == 0)
                    continue;

                shown[row.InstanceId + "\n" + row.PageId] = row.Visible;
            }

            return shown;
        }
        catch (Exception error) when (error is IOException
            or ArgumentException
            or InvalidOperationException
            or DbException)
        {
            return null;
        }
    }

    private static bool PageShown(Dictionary<string, bool> shown, string instanceId, string pageId)
    {
        if (shown.TryGetValue(instanceId + "\n" + pageId, out var visible))
            return visible;

        return true;
    }

    private static void SaveInstanceFace(GeometryInstance instance)
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            throw new InvalidOperationException("Job is not open.");

        var path = System.IO.Path.Combine(JobStore.OpenFolder, "project.sqlite");
        new GeometryStore(path).WriteInstance(instance);
    }

    private static void SaveInstancePage(string instanceId, string pageId, bool visible)
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            throw new InvalidOperationException("Job is not open.");

        var path = System.IO.Path.Combine(JobStore.OpenFolder, "project.sqlite");
        new GeometryStore(path).WritePageVisible(instanceId, pageId, visible);
    }

    private static void SaveInstanceVisible(string instanceId, bool visible)
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            throw new InvalidOperationException("Job is not open.");

        var path = System.IO.Path.Combine(JobStore.OpenFolder, "project.sqlite");
        new GeometryStore(path).WriteInstanceVisible(instanceId, visible);
    }

    private void ApplyStoredVisibility(string instanceId)
    {
        var shown = ReadInstancePages();
        if (shown is not null)
        {
            foreach (var pair in _instanceNodes)
            {
                if (!string.Equals(pair.Value.InstanceId, instanceId, StringComparison.Ordinal))
                    continue;

                if (pair.Value.Instance is not GeometryInstance instance || !OnInstancePage(instance, pair.Value.PageId))
                    continue;

                pair.Value.Visible = PageShown(shown, instanceId, pair.Value.PageId);
            }

            RefreshSummaryVisible(instanceId, shown);
        }

        PaintInstanceFaces();
        RepaintInstanceSections();
        ShowPageVisibleButtons();
    }

    private static void SavePageInstances(string pageId, bool visible)
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            throw new InvalidOperationException("Job is not open.");

        var path = System.IO.Path.Combine(JobStore.OpenFolder, "project.sqlite");
        new GeometryStore(path).WritePageSectionsVisible(pageId, visible);
    }

    private void ApplyPageInstances(string pageId)
    {
        var shown = ReadInstancePages();
        if (shown is not null)
        {
            var touched = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pair in _instanceNodes)
            {
                if (!string.Equals(pair.Value.PageId, pageId, StringComparison.Ordinal))
                    continue;

                if (pair.Value.Instance is not GeometryInstance instance || !OnInstancePage(instance, pageId))
                    continue;

                pair.Value.Visible = PageShown(shown, instance.Id, pageId);
                touched.Add(instance.Id);
            }

            foreach (var instance in _instanceRows)
            {
                if (instance.Id.Length == 0 || !OnInstancePage(instance, pageId))
                    continue;

                touched.Add(instance.Id);
            }

            foreach (var id in touched)
                RefreshSummaryVisible(id, shown);
        }

        PaintInstanceFaces();
        RepaintInstanceSections();
    }

    private void RefreshSummaryVisible(string instanceId, Dictionary<string, bool> shown)
    {
        foreach (var entry in PageItems.Items)
        {
            if (entry is not ListBoxItem item || item.Tag is not GeometryInstance instance)
                continue;

            if (!string.Equals(instance.Id, instanceId, StringComparison.Ordinal))
                continue;

            var visible = InstanceShown(instance, shown);
            if (item.Content is not Panel panel)
                continue;

            foreach (var child in panel.Children)
            {
                if (child is not ToggleButton toggle || toggle.IsChecked == visible)
                    continue;

                toggle.IsChecked = visible;
            }
        }
    }

    private void PaintSummaryColor(GeometryInstance source)
    {
        var color = source.Color ?? "";
        foreach (var entry in PageItems.Items)
        {
            if (entry is not ListBoxItem item || item.Tag is not GeometryInstance instance)
                continue;

            if (!string.Equals(instance.Id, source.Id, StringComparison.Ordinal))
                continue;

            instance.Color = color;
            if (item.Content is not Panel panel)
                continue;

            foreach (var child in panel.Children)
            {
                if (child is not Button button)
                    continue;

                button.Background = ListRowFormat.Swatch(color);
            }
        }
    }

    private void RepaintInstanceSections()
    {
        var painted = new HashSet<SheetView>();
        PaintInstanceSheet(Sheet, painted);
        PaintInstanceSheet(PageBannerSheet(), painted);
        if (_pageBannerWindow is not null)
            PaintInstanceSheet(_pageBannerWindow.View, painted);

        foreach (var tab in _sheetTabsOpen)
            PaintInstanceSheet(tab.View, painted);
    }

    private static void PaintInstanceSheet(SheetView? view, HashSet<SheetView> painted)
    {
        if (view is null || !painted.Add(view))
            return;

        view.RepaintSections();
    }

    private void ShareInstanceFace(GeometryInstance source)
    {
        foreach (var row in _instanceRows)
        {
            if (ReferenceEquals(row, source))
                continue;

            if (!string.Equals(row.Id, source.Id, StringComparison.Ordinal))
                continue;

            row.Color = source.Color;
        }

        foreach (var pair in _instanceNodes)
        {
            var other = pair.Value.Instance;
            if (other is null || ReferenceEquals(other, source))
                continue;

            if (!string.Equals(other.Id, source.Id, StringComparison.Ordinal))
                continue;

            other.Color = source.Color;
        }

        if (NextFinish is not GeometryInstance armed
            || ReferenceEquals(armed, source)
            || !string.Equals(armed.Id, source.Id, StringComparison.Ordinal))
            return;

        armed.Color = source.Color;
    }
}
