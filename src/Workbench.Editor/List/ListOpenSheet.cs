using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public sealed class ListOpenSheet : Window
{
    private ListOpenSheet(GeometryInstance instance, IReadOnlyDictionary<string, string> formulas)
    {
        Title = string.IsNullOrWhiteSpace(instance.Name) ? "Instance" : instance.Name;
        Width = 440;
        Height = 420;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        var sheet = new InstanceSheet(instance.Bag, formulas);
        Content = Body(sheet, instance);
    }

    public static void Show(Window owner, GeometryInstance instance)
    {
        // Page does not change.
        var dialog = new ListOpenSheet(instance, Formulas());
        if (owner.IsVisible)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        dialog.ShowDialog();
    }

    public static void Attach(ListBox list, Window owner, bool summary)
    {
        list.MouseDoubleClick += (_, e) =>
        {
            var instance = ListRowFormat.InstanceOf(ListRowFormat.RowItem(e.OriginalSource));
            if (instance is null)
                return;

            Show(owner, instance);
        };

        if (!summary)
            return;

        list.PreviewMouseRightButtonUp += (_, e) =>
        {
            var item = ListRowFormat.RowItem(e.OriginalSource);
            var instance = ListRowFormat.InstanceOf(item);
            if (item is null || instance is null)
                return;

            item.IsSelected = true;
            var menu = new ContextMenu();
            var properties = new MenuItem { Header = "Properties" };
            properties.Click += (_, _) => Show(owner, instance);
            var page = new MenuItem { Header = "Go To Page" };
            page.Click += (_, _) => GoToPage(instance);
            menu.Items.Add(properties);
            menu.Items.Add(page);
            menu.PlacementTarget = list;
            menu.Placement = PlacementMode.MousePoint;
            menu.IsOpen = true;
            e.Handled = true;
        };
    }

    public static void GoToPage(GeometryInstance instance)
    {
        // Page does not change.
        var shown = LastPage.ShownPageId;
        foreach (var section in instance.Sections)
        {
            if (string.IsNullOrEmpty(section.PageId) || section.PageId == shown)
                continue;

            return;
        }
    }

    private static Dictionary<string, string> Formulas()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            var rows = new AppCatalog().LoadDefinitions();
            foreach (var definition in rows)
            {
                if (string.IsNullOrEmpty(definition.Key))
                    continue;

                if (string.Equals(definition.Kind, "all", StringComparison.OrdinalIgnoreCase))
                    map[definition.Key] = definition.Expression ?? "";
            }

            foreach (var definition in rows)
            {
                if (string.IsNullOrEmpty(definition.Key))
                    continue;

                if (string.Equals(definition.Kind, "linear", StringComparison.OrdinalIgnoreCase))
                    map[definition.Key] = definition.Expression ?? "";
            }
        }
        catch (Exception error) when (error is IOException
            or ArgumentException
            or InvalidOperationException
            or System.Data.Common.DbException)
        {
        }

        return map;
    }

    private static UIElement Body(InstanceSheet sheet, GeometryInstance instance)
    {
        var panel = new DockPanel();
        var bar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        DockPanel.SetDock(bar, Dock.Bottom);
        var save = new Button
        {
            Content = "Save",
            Width = 80,
            Margin = new Thickness(12),
            IsDefault = true
        };
        save.Click += (_, _) => sheet.Save(instance);
        bar.Children.Add(save);
        panel.Children.Add(bar);

        var stack = new StackPanel { Margin = new Thickness(12, 12, 12, 0) };
        var length = sheet.Length(instance);
        stack.Children.Add(Line(
            length.Key,
            Locked(length.Value),
            length.Formula,
            length.Result.ToString(CultureInfo.InvariantCulture)));
        foreach (var row in sheet.Rows)
            stack.Children.Add(Line(row.Key, Editor(row), row.Formula, ""));

        panel.Children.Add(new ScrollViewer
        {
            Content = stack,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto
        });
        return panel;
    }

    private static UIElement Line(string key, UIElement value, string formula, string result)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 6)
        };
        row.Children.Add(new TextBlock
        {
            Text = key ?? "",
            Width = 100,
            VerticalAlignment = VerticalAlignment.Center
        });
        row.Children.Add(value);
        row.Children.Add(Note(formula));
        row.Children.Add(Note(result));
        return row;
    }

    private static TextBox Locked(string text)
    {
        return new TextBox
        {
            Text = text ?? "",
            IsReadOnly = true,
            Width = 120,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    private static TextBox Editor(InstanceSheet.Row row)
    {
        var box = new TextBox
        {
            Text = row.Value ?? "",
            Width = 120,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        box.TextChanged += (_, _) => row.Value = box.Text;
        return box;
    }

    private static TextBlock Note(string? text)
    {
        return new TextBlock
        {
            Text = text ?? "",
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
    }
}
