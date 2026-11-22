using System.Windows.Controls;

namespace Workbench.Editor;

internal static class LineField
{
    internal static TextBox Create(string? value)
    {
        return new TextBox
        {
            Text = value ?? ""
        };
    }
}
