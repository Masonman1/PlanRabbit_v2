using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _customToolHooked;

    private TreeViewItem? _customToolHot;

    private void CustomToolTreeLoaded(object sender, RoutedEventArgs e)
    {
        if (!_customToolHooked)
        {
            _customToolHooked = true;
            EditorRibbon.SelectionChanged += CustomToolRibbonChanged;
            CustomToolTree.PreviewMouseMove += CustomToolTreeHover;
            CustomToolTree.MouseLeave += CustomToolTreeLeave;
        }

        ReloadCustomTools();
    }

    private void CustomToolRibbonChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, EditorRibbon))
            return;

        if (WorkbenchBody is null || WorkbenchBody.Visibility != Visibility.Visible)
            return;

        ReloadCustomTools();
    }

    private void ReloadCustomTools()
    {
        _customToolHot = null;
        CustomToolTree.ItemsSource = ReadCustomTools();
    }

    private void CustomToolRowLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Border row || row.DataContext is not ToolTemplate tool || string.IsNullOrEmpty(tool.Id))
            return;

        var slot = NamedChild<Canvas>(row, "NodeSlot");
        if (slot is null || slot.Children.Count > 0)
            return;

        var start = new Button
        {
            Width = 16,
            Height = 16,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            BorderBrush = Brushes.Transparent,
            Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
            Visibility = Visibility.Collapsed,
            Content = ListRowFormat.Icon("OnOffGreen16.png"),
            Style = ListRowFormat.PlainButton,
            Tag = tool
        };
        start.Click += CustomToolStartClick;
        slot.Children.Add(start);
        WatchCustomToolRow(row);
    }

    private void CustomToolStartClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not ToolTemplate tool || string.IsNullOrEmpty(tool.Id))
            return;

        e.Handled = true;
        if (!PageHasScale())
            return;

        var instance = WriteArmedInstance(tool);
        if (instance is null)
            return;

        Sheet.Arm(instance);
    }

    private void CustomToolTreeHover(object sender, MouseEventArgs e)
    {
        ShowCustomToolStart(CustomToolRowAt(e.GetPosition(CustomToolTree)));
    }

    private void CustomToolTreeLeave(object sender, MouseEventArgs e)
    {
        ShowCustomToolStart(null);
    }

    private void ShowCustomToolStart(TreeViewItem? item)
    {
        if (ReferenceEquals(_customToolHot, item))
            return;

        ApplyCustomToolStart(_customToolHot, false);
        _customToolHot = item;
        ApplyCustomToolStart(item, true);
    }

    private static void ApplyCustomToolStart(TreeViewItem? item, bool shown)
    {
        if (item is null)
            return;

        var row = NamedChild<Border>(item, "NodeRow");
        if (row is not null && shown)
            AlignNodeSlot(row);

        var slot = NamedChild<Canvas>(item, "NodeSlot");
        if (slot is null || slot.Children.Count != 1 || slot.Children[0] is not Button start)
            return;

        start.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        slot.IsHitTestVisible = shown;
    }

    private TreeViewItem? CustomToolRowAt(Point point)
    {
        TreeViewItem? found = null;
        foreach (var entry in CustomToolTree.Items)
        {
            if (CustomToolTree.ItemContainerGenerator.ContainerFromItem(entry) is not TreeViewItem item)
                continue;

            if (!CustomToolRowContains(item, point))
                continue;

            found = item;
        }

        return found;
    }

    private bool CustomToolRowContains(TreeViewItem item, Point point)
    {
        if (!item.IsVisible || item.ActualHeight <= 0 || item.ActualWidth <= 0)
            return false;

        if (PresentationSource.FromVisual(item) is null)
            return false;

        var origin = item.TranslatePoint(new Point(0, 0), CustomToolTree);
        var top = origin.Y;
        var bottom = top + item.ActualHeight;
        if (point.Y < top || point.Y >= bottom)
            return false;

        var left = origin.X;
        var right = origin.X + item.ActualWidth;
        return point.X >= left && point.X < right;
    }

    private void WatchCustomToolRow(Border row)
    {
        EventHandler? align = null;
        RoutedEventHandler? unload = null;
        align = (_, _) =>
        {
            PinPageTreeRow(row);
            if (align is null || !AlignNodeSlot(row))
                return;

            row.LayoutUpdated -= align;
        };
        unload = (_, _) =>
        {
            if (align is not null)
                row.LayoutUpdated -= align;

            row.Unloaded -= unload;
            if (FindAncestor<TreeViewItem>(row) is TreeViewItem item && ReferenceEquals(_customToolHot, item))
                _customToolHot = null;
        };
        row.Unloaded += unload;
        row.LayoutUpdated += align;
        PinPageTreeRow(row);
        if (AlignNodeSlot(row))
            row.LayoutUpdated -= align;
    }

    private static List<ToolTemplate> ReadCustomTools()
    {
        try
        {
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = AppCatalog.DefaultPath(),
                Mode = SqliteOpenMode.ReadOnly
            };
            using var connection = new SqliteConnection(builder.ConnectionString);
            connection.Open();
            var rows = connection.Query<ToolTemplate>(
                """
                SELECT Id, Kind, Name, SourceId, IsDefault
                FROM ToolTemplate
                WHERE IsDefault = 0
                """).ToList();
            rows.Sort(CompareCustomTool);
            return rows;
        }
        catch (Exception)
        {
            return new List<ToolTemplate>();
        }
    }

    private static int CompareCustomTool(ToolTemplate left, ToolTemplate right)
    {
        var name = string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
        if (name != 0)
            return name;

        return string.Compare(left.Id, right.Id, StringComparison.Ordinal);
    }
}
