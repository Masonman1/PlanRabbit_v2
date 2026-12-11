using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public static class ListRowFormat
{
    private static readonly Dictionary<string, BitmapImage> IconBits = new(StringComparer.Ordinal);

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

        var text = color.Trim();
        if (text.Length != 7 || text[0] != '#'
            || !byte.TryParse(text.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var red)
            || !byte.TryParse(text.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var green)
            || !byte.TryParse(text.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var blue))
            return Brushes.Orange;

        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }

    public static Image Icon(string file)
    {
        return new Image
        {
            Width = 16,
            Height = 16,
            Stretch = Stretch.Uniform,
            IsHitTestVisible = false,
            Source = IconSource(file)
        };
    }

    public static void UseIcon(Image image, string file)
    {
        var source = IconSource(file);
        if (!ReferenceEquals(image.Source, source))
            image.Source = source;
    }

    public static readonly Style IconToggle = CreateIconToggle();

    public static readonly Style PlainButton = CreatePlainButton();

    private static Style CreateIconToggle()
    {
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        border.SetValue(Border.BorderThicknessProperty, new Thickness(0));
        border.AppendChild(presenter);
        var template = new ControlTemplate(typeof(ToggleButton))
        {
            VisualTree = border
        };
        var style = new Style(typeof(ToggleButton));
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        style.Seal();
        return style;
    }

    private static Style CreatePlainButton()
    {
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(
            FrameworkElement.HorizontalAlignmentProperty,
            new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        presenter.SetValue(
            FrameworkElement.VerticalAlignmentProperty,
            new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        border.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
        border.AppendChild(presenter);
        var template = new ControlTemplate(typeof(Button))
        {
            VisualTree = border
        };
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        style.Seal();
        return style;
    }

    public static void ApplyVisibleFace(ToggleButton toggle)
    {
        var file = toggle.IsChecked == true ? "Lightbulb16.png" : "Lightbulb16_Off.png";
        toggle.Content = Icon(file);
    }

    private static BitmapImage IconSource(string file)
    {
        if (IconBits.TryGetValue(file, out var cached))
            return cached;

        var source = new BitmapImage();
        source.BeginInit();
        source.UriSource = new Uri("pack://application:,,,/Icons/" + file, UriKind.Absolute);
        source.CacheOption = BitmapCacheOption.OnLoad;
        source.EndInit();
        source.Freeze();
        IconBits[file] = source;
        return source;
    }

    public static void Fill(
        ListBox list,
        IReadOnlyList<GeometryInstance> instances,
        Func<GeometryInstance, double> length,
        Func<GeometryInstance, bool> visible,
        string folder)
    {
        list.Items.Clear();
        foreach (var instance in instances)
        {
            list.Items.Add(new ListBoxItem
            {
                Content = Row(folder, instance, length(instance), visible(instance)),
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

    private static UIElement Row(string folder, GeometryInstance instance, double feet, bool visible)
    {
        var face = new GridLength(MainWindow.PageFaceGap + MainWindow.PageFaceButton);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = face });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = face });

        var badge = Icon("Linear16.png");
        badge.Margin = new Thickness(0, 0, 4, 0);
        var title = new TextBlock
        {
            Text = MainWindow.InstanceFaceName(folder, instance),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        var length = new TextBlock
        {
            Text = FormatLength(feet),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        var swatch = new Button
        {
            Width = 14,
            Height = 14,
            MinWidth = 0,
            MinHeight = 0,
            Margin = new Thickness(0),
            Padding = new Thickness(0),
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Background = Swatch(MainWindow.InstanceBagValue(folder, instance.Id, AppCatalog.ScaffoldColor)),
            Style = PlainButton,
            Focusable = false,
            IsTabStop = false,
            Tag = instance
        };
        var toggle = new ToggleButton
        {
            Width = 16,
            Height = 16,
            MinWidth = 0,
            MinHeight = 0,
            Margin = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Style = IconToggle,
            IsChecked = visible,
            Focusable = false,
            IsTabStop = false,
            Tag = instance
        };
        toggle.Checked += (_, _) => ApplyVisibleFace(toggle);
        toggle.Unchecked += (_, _) => ApplyVisibleFace(toggle);
        ApplyVisibleFace(toggle);
        Grid.SetColumn(badge, 0);
        Grid.SetColumn(title, 1);
        Grid.SetColumn(length, 2);
        Grid.SetColumn(swatch, 3);
        Grid.SetColumn(toggle, 4);
        grid.Children.Add(badge);
        grid.Children.Add(title);
        grid.Children.Add(length);
        grid.Children.Add(swatch);
        grid.Children.Add(toggle);
        return grid;
    }
}
