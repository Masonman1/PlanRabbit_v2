using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Syncfusion.UI.Xaml.Grid;
using Workbench.Data;

namespace Workbench.Editor;

internal static class ColorField
{
    internal static bool Matches(string? type)
    {
        return string.Equals(type, AppCatalog.TypeColor, StringComparison.Ordinal);
    }

    internal static Control Create(string? value)
    {
        return new Swatch
        {
            Background = BrushFor(value)
        };
    }

    internal static bool Owns(Control control)
    {
        return control is Swatch;
    }

    internal static void Paint(Control control, string? value)
    {
        if (control is Swatch swatch)
            swatch.Background = BrushFor(value);
    }

    internal static void UseFormulaSwatch(SfDataGrid grid)
    {
        foreach (var column in grid.Columns)
        {
            if (string.Equals(column.MappingName, "Formula", StringComparison.Ordinal))
                column.CellStyleSelector = new FormulaCells();
        }
    }

    internal static bool TryPick(Window? owner, string? current, out string hex)
    {
        hex = "";
        if (owner is null)
            return false;

        return ColorDialog.TryPick(owner, current, out hex);
    }

    private static Brush BrushFor(string? text)
    {
        if (text is not null)
        {
            var trimmed = text.Trim();
            if (trimmed.Length == 7
                && trimmed[0] == '#'
                && byte.TryParse(trimmed.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var red)
                && byte.TryParse(trimmed.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var green)
                && byte.TryParse(trimmed.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var blue))
            {
                var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
                brush.Freeze();
                return brush;
            }
        }

        return Brushes.White;
    }

    private sealed class Swatch : Control
    {
        public Swatch()
        {
            MinHeight = 22;
            Focusable = false;
            IsTabStop = false;
            Cursor = Cursors.Hand;
            var face = new FrameworkElementFactory(typeof(Border));
            face.SetValue(Border.BorderBrushProperty, Brushes.Gray);
            face.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            face.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
            Template = new ControlTemplate(typeof(Swatch))
            {
                VisualTree = face
            };
        }
    }

    private sealed class HexBrush : IValueConverter
    {
        internal static readonly HexBrush Instance = new();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return BrushFor(value as string);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }

    private sealed class FormulaCells : StyleSelector
    {
        private readonly Style _color = Chip();

        public override Style? SelectStyle(object item, DependencyObject container)
        {
            if (item is not IComputedRow row || !Matches(row.Type))
                return null;

            return _color;
        }

        private static Style Chip()
        {
            var chip = new FrameworkElementFactory(typeof(Swatch));
            chip.SetBinding(Control.BackgroundProperty, new Binding(nameof(IComputedRow.Formula))
            {
                Mode = BindingMode.OneWay,
                Converter = HexBrush.Instance
            });
            chip.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 3, 4, 3));
            chip.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            chip.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Stretch);
            var root = new FrameworkElementFactory(typeof(Border));
            root.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            root.AppendChild(chip);
            var style = new Style(typeof(GridCell));
            style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(GridCell))
            {
                VisualTree = root
            }));
            style.Seal();
            return style;
        }
    }
}
