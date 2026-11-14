using System.Drawing;
using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using FormsColorDialog = System.Windows.Forms.ColorDialog;

namespace Workbench.Editor;

public static class ColorDialog
{
    public static bool TryPick(Window owner, string? current, out string hex)
    {
        using var dialog = new FormsColorDialog
        {
            FullOpen = true,
            Color = ToDrawing(current)
        };

        var helper = new WindowInteropHelper(owner);
        if (dialog.ShowDialog(new Owner(helper.EnsureHandle())) != System.Windows.Forms.DialogResult.OK)
        {
            hex = "";
            return false;
        }

        var color = dialog.Color;
        hex = string.Create(CultureInfo.InvariantCulture, $"#{color.R:X2}{color.G:X2}{color.B:X2}");
        return true;
    }

    private static Color ToDrawing(string? text)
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
                return Color.FromArgb(red, green, blue);
            }
        }

        return Color.Black;
    }

    private sealed class Owner(IntPtr handle) : System.Windows.Forms.IWin32Window
    {
        public IntPtr Handle { get; } = handle;
    }
}
