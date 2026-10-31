using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public static class ListRowFormat
{
    public static string FormatLength(double feet)
    {
        if (!double.IsFinite(feet))
            feet = 0;

        return feet.ToString("0.0", CultureInfo.InvariantCulture) + " FT";
    }

    public static Brush Swatch(string? color)
    {
        if (string.IsNullOrWhiteSpace(color))
            return Brushes.Orange;

        try
        {
            var converted = ColorConverter.ConvertFromString(color.Trim());
            if (converted is Color parsed)
            {
                var brush = new SolidColorBrush(parsed);
                brush.Freeze();
                return brush;
            }
        }
        catch (FormatException)
        {
        }
        catch (NotSupportedException)
        {
        }

        return Brushes.Orange;
    }

    public static UIElement Row(string? name, string? color, double feet)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var swatch = new Border
        {
            Width = 14,
            Height = 14,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Background = Swatch(color),
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1)
        };
        var title = new TextBlock
        {
            Text = name ?? "",
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        var length = new TextBlock
        {
            Text = FormatLength(feet),
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(title, 1);
        Grid.SetColumn(length, 2);
        grid.Children.Add(swatch);
        grid.Children.Add(title);
        grid.Children.Add(length);
        return grid;
    }

    public static void Fill(ListBox list, IReadOnlyList<GeometryInstance> instances, Func<GeometryInstance, double> length)
    {
        list.Items.Clear();
        foreach (var instance in instances)
        {
            list.Items.Add(new ListBoxItem
            {
                Content = Row(instance.Name, instance.Color, length(instance)),
                Tag = instance,
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            });
        }
    }

    public static ListBoxItem? RowItem(object? source)
    {
        var current = source as DependencyObject;
        while (current is not null)
        {
            if (current is ListBoxItem item)
                return item;

            if (current is not Visual)
                return null;

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    public static GeometryInstance? InstanceOf(ListBoxItem? item)
    {
        return item?.Tag as GeometryInstance;
    }
}

public partial class MainWindow
{
    private bool _instanceListsReady;

    private ListBox? _pageList;

    private ListBox? _summaryList;

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        EnsureInstanceLists();
    }

    private void EnsureInstanceLists()
    {
        if (_instanceListsReady || Content is not DockPanel dock)
            return;

        _instanceListsReady = true;
        var host = new Grid { Width = 240 };
        host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _pageList = new ListBox { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        _summaryList = new ListBox { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        Grid.SetRow(_summaryList, 1);
        host.Children.Add(_pageList);
        host.Children.Add(_summaryList);
        DockPanel.SetDock(host, Dock.Left);
        if (dock.Children.Count == 0)
            dock.Children.Add(host);
        else
            dock.Children.Insert(dock.Children.Count - 1, host);

        ListOpenSheet.Attach(_pageList, this, summary: false);
        ListOpenSheet.Attach(_summaryList, this, summary: true);
        AttachListArm(_pageList);
        AttachListArm(_summaryList);
        Activated += (_, _) => ReloadInstanceLists();
        ReloadInstanceLists();
    }

    private void ReloadInstanceLists()
    {
        if (_pageList is null || _summaryList is null)
            return;

        var instances = LoadListedInstances();
        var sections = SectionsOnPage(instances, LastPage.ShownPageId);
        var pageRows = PageList(sections, instances);
        ListRowFormat.Fill(_pageList, pageRows, instance => PageListLength(instance, sections));
        ListRowFormat.Fill(_summaryList, SummaryList(instances), SummaryListLength);
    }

    private static IReadOnlyList<GeometryInstance> LoadListedInstances()
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return Array.Empty<GeometryInstance>();

        try
        {
            var path = Path.Combine(JobStore.OpenFolder, "project.sqlite");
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

    private static List<GeometrySection> SectionsOnPage(IReadOnlyList<GeometryInstance> instances, string pageId)
    {
        var sections = new List<GeometrySection>();
        if (string.IsNullOrEmpty(pageId))
            return sections;

        foreach (var instance in instances)
        {
            foreach (var section in instance.Sections)
            {
                if (section.PageId == pageId)
                    sections.Add(section);
            }
        }

        return sections;
    }
}
