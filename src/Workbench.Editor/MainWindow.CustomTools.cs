using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _customToolHooked;

    private void CustomToolTreeLoaded(object sender, RoutedEventArgs e)
    {
        if (!_customToolHooked)
        {
            _customToolHooked = true;
            EditorRibbon.SelectionChanged += CustomToolRibbonChanged;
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
        var nodes = new ObservableCollection<SlotItem>();
        foreach (var tool in ReadCustomTools())
        {
            nodes.Add(new SlotItem
            {
                Name = tool.Name,
                Id = tool.Id,
                Tag = tool
            });
        }

        CustomToolTree.ItemsSource = nodes;
    }

    private void CustomToolRowReady(object sender, SlotRowArgs e)
    {
        if (e.Row.DataContext is not SlotItem node || node.Tag is not ToolTemplate tool || string.IsNullOrEmpty(tool.Id))
            return;

        var slot = SlotTreeView.NamedChild<Canvas>(e.Row, "NodeSlot");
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
        SlotTreeView.SetShowOnHover(start, true);
        start.Click += CustomToolStartClick;
        slot.Children.Add(start);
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
